(function () {
    'use strict';

    const stateKey = 'gtec:pwa:attachment:return-state';
    const attachmentShareStates = new Map();
    let activePreparedPreviewFile = null;
    let activeExternalShareUrl = null;

    function isWindowsPlatform() {
        const userAgent = navigator.userAgent || '';
        const platform = navigator.userAgentData?.platform || navigator.platform || '';
        return /Windows/i.test(userAgent) || /Win/i.test(platform);
    }

    function isStandalone() {
        return window.matchMedia('(display-mode: standalone)').matches ||
            window.matchMedia('(display-mode: window-controls-overlay)').matches ||
            window.navigator.standalone === true;
    }

    function savePageState() {
        const data = {
            url: location.pathname + location.search + location.hash,
            scrollX: window.scrollX,
            scrollY: document.querySelector('[data-pwa-content-scroll]')?.scrollTop || window.scrollY,
            savedAt: Date.now()
        };
        sessionStorage.setItem(stateKey, JSON.stringify(data));
        history.replaceState(Object.assign({}, history.state, { gtecAttachmentReturn: data }), '');
    }

    function restorePageState() {
        let data;
        try { data = JSON.parse(sessionStorage.getItem(stateKey) || 'null'); } catch { data = null; }
        if (!data || data.url !== location.pathname + location.search + location.hash || Date.now() - data.savedAt > 30 * 60 * 1000) return;
        requestAnimationFrame(function () {
            const scroller = document.querySelector('[data-pwa-content-scroll]');
            if (scroller) scroller.scrollTop = data.scrollY || 0;
            else window.scrollTo(data.scrollX || 0, data.scrollY || 0);
        });
        sessionStorage.removeItem(stateKey);
    }

    function ensureAttachmentMessageLayer() {
        // 702：附件訊息不再使用全畫面／右側訊息層。
        return null;
    }

    function hideAttachmentMessage() {
        // 保留相容呼叫；不再有 Drawer／Toast DOM。
    }

    function toast(message) {
        const text = String(message || '附件操作發生未明錯誤。');
        traceShare(`畫面訊息：${text}`);

        const result = document.getElementById('pwa_attachment_diagnostic_result');
        if (result) {
            result.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
        }
    }

    function showActionNoticeModal(titleText, message) {
        const title = document.querySelector('[data-pwa-copy-notice-title]');
        const body = document.querySelector('[data-pwa-copy-notice-message]');
        if (title) title.textContent = titleText || '系統提示';
        if (body) body.textContent = message || '操作完成。';

        const opener = document.querySelector('[data-pwa-copy-notice-open]');
        if (opener) {
            opener.click();
            return;
        }

        toast(message || '操作完成。');
    }

    function showBrowserOnlyNotice() {
        showActionNoticeModal('瀏覽器下載說明', '請使用瀏覽器開啟 GTec Hub，再下載附件。');
    }

    function showCopyNoticeModal(message) {
        showActionNoticeModal('複製完成', message || '下載連結已複製到剪貼簿。');
    }

    function traceShare(message) {
        const line = `[${new Date().toLocaleTimeString()}] ${message}`;
        console.log('[GTec PWA Share]', message);
        const result = document.getElementById('pwa_attachment_diagnostic_result');
        if (result) {
            const existing = result.textContent && result.textContent !== '尚未測試。' ? result.textContent + '\n' : '';
            result.textContent = existing + line;
        }
    }

    function getAttachment(menu) {
        return {
            id: Number(menu.dataset.attachmentId),
            name: menu.dataset.fileName || '附件',
            extension: menu.dataset.fileExtension || '',
            size: menu.dataset.fileSize || '-',
            updated: menu.dataset.fileUpdated || '-',
            canPreview: menu.dataset.canPreview === 'true'
        };
    }

    function getAttachmentFromAction(actionElement) {
        const source = actionElement?.closest('[data-pwa-attachment-menu]') || actionElement;

        if (!source) return null;

        return {
            id: Number(source.dataset.attachmentId),
            name: source.dataset.fileName || '附件',
            extension: source.dataset.fileExtension || '',
            size: source.dataset.fileSize || '-',
            updated: source.dataset.fileUpdated || '-',
            canPreview: source.dataset.canPreview === 'true'
        };
    }

    function baseUrl(file, action) {
        return `/Pwa/Attachments/${encodeURIComponent(file.id)}/${action}`;
    }

    async function copyText(value) {
        if (navigator.clipboard?.writeText) return navigator.clipboard.writeText(value);
        const input = document.createElement('textarea');
        input.value = value;
        input.style.position = 'fixed';
        input.style.opacity = '0';
        document.body.appendChild(input);
        input.select();
        document.execCommand('copy');
        input.remove();
    }


    function downloadWithoutLeavingPwa(url) {
        savePageState();

        // Trigger the download synchronously from the user's click event. Edge PWA
        // may block downloads started later through a hidden iframe, timeout or await.
        const link = document.createElement('a');
        link.href = url;
        link.download = '';
        link.rel = 'noopener';
        link.className = 'hidden';
        link.setAttribute('aria-hidden', 'true');
        document.body.appendChild(link);
        link.click();
        link.remove();

        toast('已開始下載；完成後返回 GTec Hub 會恢復原本位置。');
    }

    function openNewWindow(url) {
        savePageState();
        const opened = window.open(url, '_blank', 'noopener,noreferrer');
        if (!opened) toast('瀏覽器已封鎖新視窗，請允許彈出視窗或改用下載。');
    }



    function getShareState(fileId) {
        return attachmentShareStates.get(fileId) || {
            status: 'idle',
            file: null,
            error: null
        };
    }

    function setShareState(fileId, status, file, error) {
        const state = {
            status: status,
            file: file || null,
            error: error || null
        };
        attachmentShareStates.set(fileId, state);
        updateShareActionState(fileId, status);
        return state;
    }

    function updateShareActionState(fileId, status) {
        document.querySelectorAll('[data-pwa-share-control][data-attachment-id="' + String(fileId) + '"]').forEach(function (control) {
            const indicator = control.querySelector('[data-pwa-share-indicator]');
            const indicatorText = control.querySelector('[data-pwa-share-indicator-text]');
            const indicatorIcon = indicator?.querySelector('i');
            const shareButton = control.querySelector('[data-pwa-share-button]');
            const shareButtonText = control.querySelector('[data-pwa-share-button-text]');
            const shareButtonIcon = control.querySelector('[data-pwa-share-button-icon]');
            const refreshButton = control.querySelector('[data-pwa-refresh-button]');

            if (indicatorText) {
                indicatorText.textContent = status === 'loading'
                    ? '準備中'
                    : status === 'ready'
                        ? '已準備'
                        : status === 'error'
                            ? '準備失敗'
                            : '點選檔名準備';
            }

            if (indicatorIcon) {
                indicatorIcon.className = 'ki-filled';
                if (status === 'loading') {
                    indicatorIcon.classList.add('ki-loading', 'animate-spin');
                } else if (status === 'ready') {
                    indicatorIcon.classList.add('ki-check-circle', 'text-success');
                } else if (status === 'error') {
                    indicatorIcon.classList.add('ki-information-2', 'text-destructive');
                } else {
                    indicatorIcon.classList.add('ki-information-2');
                }
            }

            if (shareButton) {
                shareButton.classList.remove('kt-btn-outline', 'kt-btn-primary');
                shareButton.classList.add(status === 'ready' ? 'kt-btn-primary' : 'kt-btn-outline');
                shareButton.disabled = status === 'loading';
                shareButton.setAttribute('aria-busy', status === 'loading' ? 'true' : 'false');
                shareButton.title = status === 'ready' ? '分享附件' : status === 'loading' ? '附件準備中' : '準備分享附件';
            }

            if (shareButtonIcon) {
                shareButtonIcon.className = 'ki-filled';
                if (status === 'loading') {
                    shareButtonIcon.classList.add('ki-loading', 'animate-spin');
                } else if (status === 'error') {
                    shareButtonIcon.classList.add('ki-arrows-circle');
                } else {
                    shareButtonIcon.classList.add('ki-paper-plane');
                }
            }

            if (shareButtonText) {
                shareButtonText.textContent = status === 'loading'
                    ? '準備中'
                    : status === 'ready'
                        ? '分享'
                        : status === 'error'
                            ? '重新準備'
                            : '準備分享';
            }

            refreshButton?.classList.toggle('hidden', status !== 'ready' && status !== 'error');
        });
    }

    function normalizeMimeType(value) {
        return String(value || 'application/octet-stream').split(';')[0].trim() || 'application/octet-stream';
    }

    function prepareShareFile(file, force) {
        const existing = getShareState(file.id);
        if (!force && (existing.status === 'ready' || existing.status === 'loading')) {
            return;
        }

        if (force && existing.status === 'loading') {
            return;
        }

        if (typeof navigator.share !== 'function') {
            const error = new Error('此裝置或瀏覽器不支援原生分享功能。');
            setShareState(file.id, 'error', null, error);
            toast(error.message);
            return;
        }

        if (!navigator.onLine) {
            const error = new Error('目前處於離線狀態，無法取得附件。');
            setShareState(file.id, 'error', null, error);
            toast(error.message);
            return;
        }

        setShareState(file.id, 'loading');
        traceShare(`附件 ${file.id}：開始準備 ${file.name}`);

        fetch(baseUrl(file, 'Download'), {
            credentials: 'same-origin',
            cache: 'no-store',
            headers: { 'X-PWA-Attachment-Share': '1' }
        }).then(function (response) {
            if (!response.ok) {
                throw new Error(response.status === 403
                    ? '您沒有分享此附件的權限。'
                    : response.status === 404
                        ? '附件不存在或已移除。'
                        : `附件讀取失敗：HTTP ${response.status}`);
            }

            const responseType = normalizeMimeType(response.headers.get('Content-Type'));
            if (responseType === 'text/html' || responseType === 'application/xhtml+xml') {
                throw new Error('後端回傳 HTML，可能是登入頁或錯誤頁。');
            }

            return response.blob().then(function (blob) {
                return { blob: blob, responseType: responseType };
            });
        }).then(function (result) {
            if (!result.blob.size) {
                throw new Error('附件內容為空檔案。');
            }

            const mimeType = normalizeMimeType(result.blob.type || result.responseType);
            const sharedFile = new File([result.blob], file.name, {
                type: mimeType,
                lastModified: Date.now()
            });
            const shareData = { files: [sharedFile] };

            if (typeof navigator.canShare === 'function' && !navigator.canShare(shareData)) {
                throw new Error(`系統不支援此附件：${sharedFile.name}／${sharedFile.type}`);
            }

            setShareState(file.id, 'ready', sharedFile, null);
            traceShare(`附件 ${file.id}：準備完成 ${sharedFile.name} / ${sharedFile.type} / ${sharedFile.size} bytes`);
        }).catch(function (error) {
            setShareState(file.id, 'error', null, error);
            traceShare(`附件 ${file.id}：準備失敗 ${error?.name || 'Error'} / ${error?.message || error}`);
            toast(`附件 ${file.id} 準備失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`);
        });
    }

    function shareAttachment(file) {
        const state = getShareState(file.id);
        traceShare(`附件 ${file.id}：按下分享，狀態=${state.status}`);

        if (state.status === 'idle') {
            prepareShareFile(file);
            toast('正在準備附件，完成後請再按一次「分享附件」。');
            return;
        }

        if (state.status === 'loading') {
            toast('附件仍在準備中，完成後請再按一次「分享附件」。');
            return;
        }

        if (state.status === 'error') {
            prepareShareFile(file);
            toast('正在重新準備附件，完成後請再按一次「分享附件」。');
            return;
        }

        if (state.status !== 'ready' || !state.file) {
            toast('附件狀態異常，請重新開啟選單再試。');
            return;
        }

        const shareData = { files: [state.file] };
        if (typeof navigator.canShare === 'function' && !navigator.canShare(shareData)) {
            toast(`目前裝置不支援分享：${state.file.name}／${state.file.type}`);
            return;
        }

        // 此處之前不可加入 alert、fetch、await、Modal 或 setTimeout。
        traceShare(`附件 ${file.id}：立即呼叫 navigator.share`);

        let sharePromise;
        try {
            sharePromise = navigator.share(shareData);
        } catch (error) {
            traceShare(`附件 ${file.id}：navigator.share 同步失敗 ${error?.name || 'Error'} / ${error?.message || '未知錯誤'}`);
            toast(`分享失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`);
            return;
        }

        sharePromise.then(function () {
            traceShare(`附件 ${file.id}：分享流程完成`);
        }).catch(function (error) {
            if (error?.name === 'AbortError') {
                traceShare(`附件 ${file.id}：使用者取消分享`);
                return;
            }
            traceShare(`附件 ${file.id}：navigator.share 失敗 ${error?.name || 'Error'} / ${error?.message || '未知錯誤'}`);
            toast(`分享失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`);
        });
    }


    // 718：正式分享按鈕直接採用已驗證成功的測試卡事件模式。
    // 按鈕本身使用 inline onclick，不經 document capture 委派，也不進 async handleAction。
    // 720：正式附件列已改由 Announcement.cshtml 的 gtecAttachmentRowShare 處理。
    // 保留相容入口，但不再使用舊狀態機、事件委派或 alert。
    window.gtecFormalAttachmentShare = function (button) {
        if (typeof window.gtecAttachmentRowShare === 'function') {
            return window.gtecAttachmentRowShare(button);
        }
        console.error('gtecAttachmentRowShare 尚未載入');
        return false;
    };

    async function createExternalShare(file) {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
        const response = await fetch(baseUrl(file, 'ExternalShare'), {
            method: 'POST',
            credentials: 'same-origin',
            cache: 'no-store',
            headers: token ? { 'RequestVerificationToken': token } : {}
        });

        if (!response.ok) {
            let message = `HTTP ${response.status}`;
            try { message = (await response.json())?.message || message; } catch { }
            throw new Error(`無法建立附件分享連結：${message}`);
        }

        const result = await response.json();
        if (!result?.shareUrl) throw new Error('伺服器未回傳附件分享連結。');
        return result;
    }

    async function shareAttachmentByEnvironment(file) {
        const result = await createExternalShare(file);
        if (!window.gtecShare) throw new Error('分享模組尚未載入。');

        if (window.gtecShare.isNative()) {
            await window.gtecShare.shareExternalFile({
                shareUrl: result.shareUrl,
                fileName: result.fileName || file.name,
                title: file.name
            });
            return;
        }

        await window.gtecShare.shareUrl({
            title: file.name,
            text: `附件：${file.name}`,
            url: result.shareUrl
        });
    }

    async function saveAttachmentByEnvironment(file) {
        traceShare(`儲存附件開始：native=${window.gtecShare?.isNative?.() === true} / ${file.id} / ${file.name}`);
        if (!window.gtecShare?.isNative?.()) {
            downloadWithoutLeavingPwa(baseUrl(file, 'Download'));
            return;
        }

        toast('正在準備檔案，稍後會開啟系統儲存位置。');
        const result = await createExternalShare(file);
        traceShare('MAUI Native Bridge：呼叫 saveRemoteFile');
        const nativeResult = await window.gtecShare.saveExternalFile({
            shareUrl: result.shareUrl,
            fileName: result.fileName || file.name,
            title: '儲存檔案'
        });

        traceShare(`saveRemoteFile 回傳：${JSON.stringify(nativeResult || {})}`);
        if (nativeResult?.cancelled) {
            showActionNoticeModal('已取消儲存', nativeResult.message || '未儲存檔案。');
            return;
        }
        if (nativeResult && nativeResult.saved === false) {
            throw new Error(nativeResult.message || '系統未完成檔案儲存。');
        }
        if (nativeResult?.saved) {
            showActionNoticeModal('儲存完成', nativeResult.message || '檔案已儲存。');
        }
    }

    async function openAttachmentByEnvironment(file) {
        traceShare(`系統開啟開始：native=${window.gtecShare?.isNative?.() === true} / ${file.id} / ${file.name}`);
        toast('正在準備檔案，稍後會開啟系統應用程式。');
        const result = await createExternalShare(file);
        if (!window.gtecShare) throw new Error('檔案操作模組尚未載入。');
        traceShare('MAUI Native Bridge：呼叫 openRemoteFile');
        const nativeResult = await window.gtecShare.openExternalFile({
            shareUrl: result.shareUrl,
            fileName: result.fileName || file.name,
            title: '使用系統開啟'
        });

        traceShare(`openRemoteFile 回傳：${JSON.stringify(nativeResult || {})}`);
        if (nativeResult && nativeResult.opened === false) {
            throw new Error(nativeResult.message || '找不到可開啟此檔案的應用程式。');
        }
    }

    async function handleAction(actionElement, capturedFile) {
        // 072：附件資料必須在 KTUI dropdown 收合前先捕捉。
        // Mobile/MAUI 的 KTMenu.hide() 可能重掛/移動 dropdown DOM；若收合後再從 action.closest() 解析，
        // 列表頁會失去外層 data-pwa-attachment-menu，導致 open/save 靜默停止。
        const file = capturedFile || getAttachmentFromAction(actionElement);
        if (!file || !Number.isFinite(file.id) || file.id <= 0) {
            traceShare('附件動作無法解析附件資料，已停止執行');
            toast('無法識別附件資料，請重新整理後再試。');
            return;
        }
        const action = actionElement.dataset.pwaAttachmentAction;

        if (!navigator.onLine && action !== 'copy') {
            toast('目前處於離線狀態，無法取得附件。');
            return;
        }

        switch (action) {
            case 'prepare':
                prepareShareFile(file, false);
                break;
            case 'refresh':
                prepareShareFile(file, true);
                break;
            case 'preview':
                if (!file.canPreview) {
                    toast('此附件格式不支援 PWA 內預覽。');
                    return;
                }
                savePageState();
                location.assign(`${baseUrl(file, 'Preview')}?returnUrl=${encodeURIComponent(location.pathname + location.search + location.hash)}`);
                break;
            case 'share':
                shareAttachment(file);
                break;
            case 'share-link':
                try {
                    await shareAttachmentByEnvironment(file);
                } catch (error) {
                    if (error?.name === 'AbortError') break;
                    toast(`分享失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`);
                }
                break;
            case 'save':
                try {
                    await saveAttachmentByEnvironment(file);
                } catch (error) {
                    const message = `儲存失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`;
                    traceShare(message);
                    showActionNoticeModal('儲存失敗', message);
                }
                break;
            case 'open-file':
                try {
                    await openAttachmentByEnvironment(file);
                } catch (error) {
                    const message = `開啟失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`;
                    traceShare(message);
                    showActionNoticeModal('開啟失敗', message);
                }
                break;
            case 'download':
                downloadWithoutLeavingPwa(baseUrl(file, 'Download'));
                break;
            case 'copy':
                await copyText(new URL(baseUrl(file, 'Download'), location.origin).href);
                showCopyNoticeModal('下載連結已複製到剪貼簿。');
                break;
        }
    }

    function encodeHtmlAttribute(value) {
        return String(value ?? '')
            .replaceAll('&', '&amp;')
            .replaceAll('"', '&quot;')
            .replaceAll('<', '&lt;')
            .replaceAll('>', '&gt;');
    }

    function syncPlatformShareItems() {
        document.querySelectorAll('[data-pwa-attachment-action="share"]').forEach(function (button) {
            const title = button.querySelector('.kt-menu-title');
            if (title) title.textContent = '分享檔案';

            const icon = button.querySelector('i');
            if (icon) {
                icon.classList.remove('ki-share');
                icon.classList.add('ki-paper-plane');
            }
        });

        document.querySelectorAll('[data-pwa-attachment-menu]').forEach(function (menu) {
            if (menu.querySelector('[data-pwa-attachment-action="save"]')) return;
            const dropdown = menu.querySelector('.kt-menu-dropdown');
            if (!dropdown) return;

            const openItem = document.createElement('div');
            openItem.className = 'kt-menu-item';
            openItem.innerHTML = '<button type="button" class="kt-menu-link w-full text-start" data-pwa-attachment-action="open-file"'
                + ' data-attachment-id="' + (menu.dataset.attachmentId || '') + '"'
                + ' data-file-name="' + encodeHtmlAttribute(menu.dataset.fileName || '附件') + '"'
                + ' data-file-extension="' + encodeHtmlAttribute(menu.dataset.fileExtension || '') + '">'
                + '<span class="kt-menu-icon"><i class="ki-filled ki-exit-right-corner"></i></span>'
                + '<span class="kt-menu-title">使用系統開啟</span></button>';

            const saveItem = document.createElement('div');
            saveItem.className = 'kt-menu-item';
            saveItem.innerHTML = '<button type="button" class="kt-menu-link w-full text-start" data-pwa-attachment-action="save"'
                + ' data-attachment-id="' + (menu.dataset.attachmentId || '') + '"'
                + ' data-file-name="' + encodeHtmlAttribute(menu.dataset.fileName || '附件') + '"'
                + ' data-file-extension="' + encodeHtmlAttribute(menu.dataset.fileExtension || '') + '">'
                + '<span class="kt-menu-icon"><i class="ki-filled ki-cloud-download"></i></span>'
                + '<span class="kt-menu-title">儲存檔案</span></button>';

            const copyItem = dropdown.querySelector('[data-pwa-attachment-action="copy"]')?.closest('.kt-menu-item');
            if (copyItem) {
                dropdown.insertBefore(openItem, copyItem);
                dropdown.insertBefore(saveItem, copyItem);
            } else {
                dropdown.appendChild(openItem);
                dropdown.appendChild(saveItem);
            }
        });

        // 分享附件只分享實體檔案；複製下載連結仍保留為獨立操作，
        // 不再作為分享失敗時的自動替代方案。
        document.querySelectorAll('[data-pwa-attachment-action="copy"]').forEach(function (button) {
            const item = button.closest('.kt-menu-item');
            if (item) item.hidden = false;
        });
    }

    function syncAttachmentModeItems() {
        const standalone = isStandalone();

        document.querySelectorAll('[data-pwa-attachment-menu]').forEach(function (menu) {
            const canPreview = menu.dataset.canPreview === 'true';
            const previewItem = menu.querySelector('[data-pwa-preview-item]');
            if (previewItem) previewItem.hidden = !canPreview;
        });

        document.querySelectorAll('[data-pwa-preview-download]').forEach(function (button) {
            if (!standalone) return;
            button.innerHTML = '<i class="ki-filled ki-information-2"></i><span>瀏覽器下載說明</span>';
        });
    }


    function closeAttachmentActionMenu(action) {
        // 073：capture handler 會 stopPropagation，因此 KTUI 內建 dismiss 不一定有機會在 bubble 階段執行。
        // 先使用 KTMenu 靜態 hide() 關閉目前所有已展開 dropdown；此 API 不依賴 action DOM 是否被 Popper 搬移。
        try {
            if (typeof window.KTMenu?.hide === 'function') {
                window.KTMenu.hide();
            }
        } catch (error) {
            traceShare(`KTMenu.hide() 關閉附件選單失敗：${error?.message || error}`);
        }

        const dropdown = action?.closest?.('.kt-menu-dropdown');
        const triggerItem = dropdown?.closest?.('.kt-menu-item[data-kt-menu-item-trigger]')
            || action?.closest?.('.kt-menu-item[data-kt-menu-item-trigger]');

        // 若靜態 hide() 沒找到 instance，再嘗試用目前 trigger item 關閉。
        if (triggerItem?.classList?.contains('show')) {
            try {
                const menu = window.KTMenu?.getInstance?.(triggerItem);
                if (menu && typeof menu.hide === 'function') {
                    menu.hide(triggerItem);
                }
            } catch (error) {
                traceShare(`KTMenu instance 關閉附件選單失敗：${error?.message || error}`);
            }
        }

        // 最後以 DOM 狀態強制收合，確保 Mobile / MAUI WebView 點擊後畫面立即關閉。
        // 不移除/重掛節點，避免再次破壞 072 已修正的附件 context。
        if (triggerItem) {
            triggerItem.classList.remove('show');
            triggerItem.classList.remove('kt-menu-item-dropdown');
        }
        if (dropdown) {
            dropdown.classList.remove('show');
            dropdown.style.zIndex = '';
            dropdown.style.width = '';
            dropdown.style.height = '';
        }
    }

    // 使用 capture 階段先取得附件選單事件。
    // KTUI Dropdown 會在 bubble 階段關閉／攔截選單，若只用一般委派，
    // iOS/Android 上可能完全收不到「分享附件」的 click。
    document.addEventListener('click', function (event) {
        const action = event.target.closest('[data-pwa-attachment-action]');
        if (!action) return;

        const file = getAttachmentFromAction(action);
        const actionName = action.dataset.pwaAttachmentAction || 'unknown';
        traceShare(`附件動作已捕捉：${actionName}${file ? ` / ${file.id} / ${file.name}` : ' / 無附件資料'}`);

        event.preventDefault();
        event.stopPropagation();

        // 071：操作一經點選就先收起 KTUI dropdown，再執行分享／開啟／儲存／複製。
        closeAttachmentActionMenu(action);

        // 分享動作不得經過 async 共用處理器。直接在 capture 階段、
        // 原始使用者點擊的同步呼叫鏈中執行 navigator.share()，
        // 與已驗證正常的 Ready File 測試按鈕採用相同事件路徑。
        if (actionName === 'share') {
            if (!file || !Number.isFinite(file.id) || file.id <= 0) {
                traceShare('正式分享按鈕無法解析附件資料，已停止執行');
                toast('無法識別附件資料，請重新整理後再試。');
                return;
            }

            if (!navigator.onLine) {
                toast('目前處於離線狀態，無法取得附件。');
                return;
            }

            if (window.gtecShare?.isNative?.()) {
                void shareAttachmentByEnvironment(file).catch(function (error) {
                    if (error?.name === 'AbortError') return;
                    toast(`分享失敗：${error?.name || 'Error'}－${error?.message || '未知錯誤'}`);
                });
                return;
            }

            shareAttachment(file);
            return;
        }

        // 072：使用收合選單前已解析完成的附件資料，避免 Mobile KTUI hide 後 DOM context 遺失。
        void handleAction(action, file);
    }, true);

    window.addEventListener('pageshow', restorePageState);
    document.addEventListener('visibilitychange', function () { if (!document.hidden) restorePageState(); });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () {
            syncAttachmentModeItems();
            syncPlatformShareItems();
        });
    } else {
        syncAttachmentModeItems();
        syncPlatformShareItems();
    }

    let activePreviewObjectUrl = null;

    const pdfJsModuleUrl = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@6.2.108/legacy/build/pdf.min.mjs';
    const pdfJsWorkerUrl = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@6.2.108/legacy/build/pdf.worker.min.mjs';
    let pdfJsModulePromise = null;
    let activePdfDocument = null;
    let activePdfRenderToken = 0;
    let pdfZoom = 1;

    function loadPdfJs() {
        if (!pdfJsModulePromise) {
            pdfJsModulePromise = import(pdfJsModuleUrl).then(function (pdfjsLib) {
                pdfjsLib.GlobalWorkerOptions.workerSrc = pdfJsWorkerUrl;
                return pdfjsLib;
            });
        }
        return pdfJsModulePromise;
    }

    function setPdfToolbarState(content, visible, pageCount) {
        const toolbar = content?.querySelector('[data-pwa-pdf-toolbar]');
        toolbar?.classList.toggle('hidden', !visible);
        const count = content?.querySelector('[data-pwa-pdf-page-count]');
        if (count) count.textContent = visible && pageCount ? `共 ${pageCount} 頁` : '';
        const zoomLabel = content?.querySelector('[data-pwa-pdf-zoom-label]');
        if (zoomLabel) zoomLabel.textContent = `${Math.round(pdfZoom * 100)}%`;
    }

    async function renderPdfDocument(content, pdfDocument) {
        const viewer = content?.querySelector('[data-pwa-preview-viewer]');
        if (!viewer || !pdfDocument) return;

        const token = ++activePdfRenderToken;
        viewer.innerHTML = '';
        viewer.className = 'grow min-h-0 w-full overflow-auto bg-muted/40 px-2 py-3 sm:px-4';
        setPdfToolbarState(content, true, pdfDocument.numPages);

        const availableWidth = Math.max(280, viewer.clientWidth - (window.innerWidth >= 640 ? 32 : 16));
        const deviceScale = Math.min(window.devicePixelRatio || 1, 2);
        const pagesRoot = document.createElement('div');
        pagesRoot.className = 'mx-auto flex w-full flex-col items-center gap-3 sm:gap-4';
        viewer.appendChild(pagesRoot);

        for (let pageNumber = 1; pageNumber <= pdfDocument.numPages; pageNumber += 1) {
            if (token !== activePdfRenderToken) return;

            const page = await pdfDocument.getPage(pageNumber);
            const baseViewport = page.getViewport({ scale: 1 });
            const fitScale = availableWidth / baseViewport.width;
            const displayScale = Math.max(0.25, fitScale * pdfZoom);
            const displayViewport = page.getViewport({ scale: displayScale });
            const renderViewport = page.getViewport({ scale: displayScale * deviceScale });

            const pageShell = document.createElement('section');
            pageShell.className = 'relative bg-white shadow-sm ring-1 ring-border/70';
            pageShell.style.width = `${Math.floor(displayViewport.width)}px`;
            pageShell.style.maxWidth = '100%';
            pageShell.setAttribute('aria-label', `第 ${pageNumber} 頁`);

            const canvas = document.createElement('canvas');
            canvas.width = Math.floor(renderViewport.width);
            canvas.height = Math.floor(renderViewport.height);
            canvas.style.width = `${Math.floor(displayViewport.width)}px`;
            canvas.style.height = `${Math.floor(displayViewport.height)}px`;
            canvas.style.maxWidth = '100%';
            canvas.className = 'block h-auto bg-white';
            pageShell.appendChild(canvas);

            const pageBadge = document.createElement('span');
            pageBadge.className = 'absolute bottom-2 end-2 rounded-md bg-black/65 px-2 py-1 text-[11px] text-white';
            pageBadge.textContent = `${pageNumber} / ${pdfDocument.numPages}`;
            pageShell.appendChild(pageBadge);
            pagesRoot.appendChild(pageShell);

            const context = canvas.getContext('2d', { alpha: false });
            await page.render({ canvasContext: context, viewport: renderViewport }).promise;
        }
    }

    async function createPdfViewer(content, blob) {
        const pdfjsLib = await loadPdfJs();
        const data = new Uint8Array(await blob.arrayBuffer());
        activePdfDocument?.destroy?.();
        activePdfDocument = await pdfjsLib.getDocument({ data }).promise;
        pdfZoom = 1;
        await renderPdfDocument(content, activePdfDocument);
    }

    function previewErrorCopy(status) {
        switch (status) {
            case 401: return { code: '401 Error', title: '登入狀態已失效', message: '請重新登入 GTec Hub 後再開啟附件。' };
            case 403: return { code: '403 Error', title: '沒有附件存取權限', message: '您的帳號目前無法查看此附件。' };
            case 404: return { code: '404 Error', title: '找不到附件', message: '附件可能已移除、停用或不存在。' };
            case 415: return { code: '415 Error', title: '此格式不支援站內預覽', message: '請改用一般瀏覽器開啟後下載附件。' };
            case 408: return { code: '408 Error', title: '附件載入逾時', message: '網路連線可能不穩定，請重新整理後再試。' };
            case 503: return { code: '503 Error', title: '附件服務暫時無法使用', message: '服務目前無法回應，請稍後再試；需要下載時請改用一般瀏覽器。' };
            default: return { code: `${status || 0} Error`, title: '附件暫時無法預覽', message: '請稍後重試；需要下載時請改用一般瀏覽器。' };
        }
    }

    function showPreviewError(host, status) {
        const copy = previewErrorCopy(status);
        host.querySelector('[data-pwa-preview-loading]')?.classList.add('hidden');
        host.querySelector('[data-pwa-preview-content]')?.classList.add('hidden');
        const error = host.querySelector('[data-pwa-preview-error]');
        error?.classList.remove('hidden');
        const code = host.querySelector('[data-pwa-preview-error-code]');
        const title = host.querySelector('[data-pwa-preview-error-title]');
        const message = host.querySelector('[data-pwa-preview-error-message]');
        if (code) code.textContent = copy.code;
        if (title) title.textContent = copy.title;
        if (message) message.textContent = copy.message;
    }

    function setPreviewShareReady(ready) {
        document.querySelectorAll('[data-pwa-preview-share]').forEach(function (button) {
            button.disabled = false;
            button.removeAttribute('disabled');
            button.dataset.pwaPreviewReady = ready ? 'true' : 'false';
            button.setAttribute('aria-disabled', ready ? 'false' : 'true');
            button.title = ready ? '分享附件連結' : '分享連結準備中';
        });
        document.querySelectorAll('[data-pwa-preview-share-icon]').forEach(function (icon) {
            icon.className = ready
                ? 'ki-filled ki-paper-plane'
                : 'ki-filled ki-loading animate-spin';
        });
    }

    function sharePreparedExternalLink() {
        if (!activeExternalShareUrl) {
            toast('分享連結仍在準備中，請稍候。');
            return;
        }
        const fileName = document.querySelector('[data-pwa-preview-host]')?.dataset.fileName || '附件';
        const shareData = { title: fileName, text: `附件：${fileName}`, url: activeExternalShareUrl };
        if (typeof navigator.share !== 'function') {
            navigator.clipboard?.writeText(activeExternalShareUrl);
            toast('此瀏覽器不支援原生分享，已複製附件連結。');
            return;
        }
        try {
            const promise = navigator.share(shareData);
            promise?.catch(function (error) {
                if (error?.name !== 'AbortError') toast(`分享失敗：${error?.name || 'Error'} - ${error?.message || '未知錯誤'}`);
            });
        } catch (error) {
            toast(`分享失敗：${error?.name || 'Error'} - ${error?.message || '未知錯誤'}`);
        }
    }

    async function prepareExternalShareLink(host) {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
        const response = await fetch(host.dataset.externalShareUrl, {
            method: 'POST',
            credentials: 'same-origin',
            cache: 'no-store',
            headers: token ? { 'RequestVerificationToken': token } : {}
        });
        if (!response.ok) {
            let message = `HTTP ${response.status}`;
            try { message = (await response.json())?.message || message; } catch { }
            throw new Error(`無法建立附件分享連結：${message}`);
        }
        const result = await response.json();
        if (!result?.shareUrl) throw new Error('伺服器未回傳分享連結。');
        activeExternalShareUrl = result.shareUrl;
        setPreviewShareReady(true);
        return result;
    }

    async function loadPwaAttachmentPreview(host) {
        if (!host) return;
        activePreparedPreviewFile = null;
        activeExternalShareUrl = null;
        setPreviewShareReady(false);
        if (!navigator.onLine) {
            showPreviewError(host, 0);
            return;
        }

        const loading = host.querySelector('[data-pwa-preview-loading]');
        const content = host.querySelector('[data-pwa-preview-content]');
        const nonPdf = host.querySelector('[data-pwa-preview-nonpdf]');
        const error = host.querySelector('[data-pwa-preview-error]');
        loading?.classList.remove('hidden');
        content?.classList.add('hidden');
        nonPdf?.classList.add('hidden');
        error?.classList.add('hidden');
        const viewerHost = content?.querySelector('[data-pwa-preview-viewer]');
        if (viewerHost) viewerHost.innerHTML = '';
        setPdfToolbarState(content, false, 0);

        try {
            await prepareExternalShareLink(host);
            const kind = host.dataset.previewKind;
            if (kind === 'pdf') {
                const response = await fetch(host.dataset.contentUrl, {
                    credentials: 'same-origin',
                    cache: 'no-store',
                    headers: { 'X-PWA-Attachment-Prepare': '1' }
                });
                if (!response.ok) {
                    showPreviewError(host, response.status);
                    return;
                }
                const blob = await response.blob();
                if (!blob.size) throw new Error('附件內容為空檔案。');
                if (activePreviewObjectUrl) URL.revokeObjectURL(activePreviewObjectUrl);
                activePdfRenderToken += 1;
                activePdfDocument?.destroy?.();
                activePdfDocument = null;
                activePreviewObjectUrl = URL.createObjectURL(blob);
                loading?.classList.add('hidden');
                content?.classList.remove('hidden');
                await createPdfViewer(content, blob);
            } else {
                loading?.classList.add('hidden');
                nonPdf?.classList.remove('hidden');
            }
        } catch (errorValue) {
            console.error('[PWA Attachment Preview] prepare failed', errorValue);
            activePreparedPreviewFile = null;
            activeExternalShareUrl = null;
            setPreviewShareReady(false);
            showPreviewError(host, 503);
            const message = host.querySelector('[data-pwa-preview-error-message]');
            if (message && errorValue?.message) {
                message.textContent = `檔案準備失敗：${errorValue.message}`;
            }
        }
    }

    function initPwaAttachmentPreview() {
        const host = document.querySelector('[data-pwa-preview-host]');
        if (!host) return;

        document.querySelectorAll('[data-pwa-preview-share]').forEach(function (button) {
            button.removeAttribute('disabled');
            button.addEventListener('click', function (event) {
                event.preventDefault();
                event.stopPropagation();
                if (button.dataset.pwaPreviewReady !== 'true' || !activeExternalShareUrl) {
                    toast('分享連結仍在準備中，請稍候。');
                    return;
                }
                sharePreparedExternalLink();
            });
        });

        host.querySelector('[data-pwa-preview-retry]')?.addEventListener('click', function () {
            loadPwaAttachmentPreview(host);
        });

        const content = host.querySelector('[data-pwa-preview-content]');
        content?.querySelector('[data-pwa-pdf-zoom-in]')?.addEventListener('click', async function () {
            if (!activePdfDocument || pdfZoom >= 2.5) return;
            pdfZoom = Math.min(2.5, pdfZoom + 0.25);
            await renderPdfDocument(content, activePdfDocument);
        });
        content?.querySelector('[data-pwa-pdf-zoom-out]')?.addEventListener('click', async function () {
            if (!activePdfDocument || pdfZoom <= 0.5) return;
            pdfZoom = Math.max(0.5, pdfZoom - 0.25);
            await renderPdfDocument(content, activePdfDocument);
        });
        content?.querySelector('[data-pwa-pdf-fit-width]')?.addEventListener('click', async function () {
            if (!activePdfDocument) return;
            pdfZoom = 1;
            await renderPdfDocument(content, activePdfDocument);
        });

        host.querySelector('[data-pwa-preview-download]')?.addEventListener('click', function () {
            const file = {
                id: Number((host.dataset.downloadUrl || '').match(/Attachments\/(\d+)/)?.[1] || 0),
                name: document.querySelector('[data-pwa-attachment-menu]')?.dataset.fileName || '附件',
                canPreview: true
            };

            if (isStandalone()) {
                showBrowserOnlyNotice();
                return;
            }

            if (file.id) downloadWithoutLeavingPwa(baseUrl(file, 'Download'));
            else downloadWithoutLeavingPwa(host.dataset.downloadUrl);
        });

        loadPwaAttachmentPreview(host);
    }

    window.addEventListener('beforeunload', function () {
        if (activePreviewObjectUrl) URL.revokeObjectURL(activePreviewObjectUrl);
        activePdfRenderToken += 1;
        activePdfDocument?.destroy?.();
        activePdfDocument = null;
        activePreparedPreviewFile = null;
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initPwaAttachmentPreview);
    } else {
        initPwaAttachmentPreview();
    }

    window.GTecPwaAttachments = { isStandalone, isWindowsPlatform, savePageState, restorePageState, downloadWithoutLeavingPwa, loadPwaAttachmentPreview, showBrowserOnlyNotice };

})();
