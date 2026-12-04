(function (window, document) {
    'use strict';

    function decodeFileName(value) {
        if (!value) return '';
        try { return decodeURIComponent(value); } catch (_) { return value; }
    }

    function getFileName(response, fallback) {
        const disposition = response.headers.get('content-disposition') || '';
        const utf8 = disposition.match(/filename\*=UTF-8''([^;]+)/i);
        if (utf8 && utf8[1]) return decodeFileName(utf8[1].replace(/^"|"$/g, ''));
        const simple = disposition.match(/filename="?([^";]+)"?/i);
        if (simple && simple[1]) return simple[1].trim();
        return fallback || 'download';
    }

    function triggerDownload(blob, fileName) {
        const objectUrl = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = objectUrl;
        anchor.download = fileName || 'download';
        anchor.style.display = 'none';
        document.body.appendChild(anchor);
        anchor.click();
        anchor.remove();
        window.setTimeout(function () { URL.revokeObjectURL(objectUrl); }, 1000);
    }

    function showError(message) {
        if (typeof window.gtecShowToast === 'function') {
            window.gtecShowToast({ type: 'destructive', title: '下載失敗', message: message || '檔案下載失敗，請稍後再試。' });
            return;
        }
        console.error(message || '檔案下載失敗。');
    }

    function isPdfViewerUrl(value) {
        if (!value) return false;
        try {
            const parsed = new URL(value, window.location.href);
            return parsed.origin === window.location.origin
                && /^\/PdfViewer\/[0-9a-f]{32}(?:$|[/?#])/i.test(parsed.pathname + parsed.search + parsed.hash);
        } catch (_) {
            return false;
        }
    }

    async function download(url, options) {
        const opts = options || {};
        const loading = window.GTecLoading;
        try {
            loading?.show({
                title: opts.title || '正在下載檔案...',
                message: opts.message || '正在準備檔案，請稍候。'
            });

            const requestHeaders = Object.assign({
                'X-Requested-With': 'XMLHttpRequest'
            }, opts.headers || {});

            // 一般檔案操作不要宣告為強制下載：若伺服器回傳 PDF，
            // PdfPreviewActionFilter 會導向站內 PDF.js Viewer。
            // 只有 Viewer 內明確按「下載」等操作才送出 X-GTec-Download。
            if (opts.forceDownload === true) {
                requestHeaders['X-GTec-Download'] = 'true';
            }

            const response = await fetch(url, {
                method: opts.method || 'GET',
                credentials: 'same-origin',
                headers: requestHeaders,
                body: opts.body || null,
                redirect: 'follow'
            });

            // fetch 會自動跟隨 MVC 的 PDF Viewer Redirect，因此最終回應會是 HTML。
            // 在把 HTML 誤判成下載錯誤前，先切換到 PDF.js Viewer。
            if (response.redirected && isPdfViewerUrl(response.url)) {
                window.location.assign(response.url);
                return;
            }

            if (!response.ok) {
                throw new Error('伺服器回應 ' + response.status + ' ' + response.statusText);
            }

            const contentType = (response.headers.get('content-type') || '').toLowerCase();
            if (contentType.includes('text/html')) {
                const html = await response.text();
                const text = html.replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ').trim();
                throw new Error(text ? text.slice(0, 240) : '伺服器未回傳可下載的檔案。');
            }

            const blob = await response.blob();
            if (!blob || blob.size === 0) {
                throw new Error('下載內容為空。');
            }

            const fileName = getFileName(response, opts.fileName);
            triggerDownload(blob, fileName);
        } catch (error) {
            showError(error && error.message ? error.message : '檔案下載失敗，請稍後再試。');
            throw error;
        } finally {
            loading?.hide();
        }
    }

    function shouldHandleClick(event, anchor) {
        if (!anchor || anchor.dataset.gtecDownload !== 'true') return false;
        if (event.defaultPrevented || event.button !== 0) return false;
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return false;
        if (anchor.target && anchor.target.toLowerCase() !== '_self') return false;
        const href = anchor.getAttribute('href');
        if (!href || href === '#' || href.toLowerCase().startsWith('javascript:')) return false;
        return true;
    }

    document.addEventListener('click', function (event) {
        const anchor = event.target.closest('a[data-gtec-download="true"]');
        if (!shouldHandleClick(event, anchor)) return;

        let url;
        try { url = new URL(anchor.href, window.location.href); } catch (_) { return; }
        if (url.origin !== window.location.origin) return;

        event.preventDefault();
        download(url.toString(), {
            fileName: anchor.getAttribute('download') || undefined,
            title: anchor.dataset.gtecDownloadTitle || '正在下載檔案...',
            message: anchor.dataset.gtecDownloadMessage || '正在準備檔案，請稍候。',
            forceDownload: anchor.dataset.gtecForceDownload === 'true'
        }).catch(function () { });
    });

    document.addEventListener('submit', function (event) {
        const form = event.target.closest('form[data-gtec-download="true"]');
        if (!form || event.defaultPrevented) return;

        event.preventDefault();
        const method = (form.method || 'GET').toUpperCase();
        const formData = new FormData(form);
        let url = new URL(form.action || window.location.href, window.location.href);
        let body = null;

        if (method === 'GET') {
            for (const pair of formData.entries()) url.searchParams.append(pair[0], pair[1]);
        } else {
            body = formData;
        }

        download(url.toString(), {
            method: method,
            body: body,
            title: form.dataset.gtecDownloadTitle || '正在下載檔案...',
            message: form.dataset.gtecDownloadMessage || '正在準備檔案，請稍候。',
            forceDownload: form.dataset.gtecForceDownload === 'true'
        }).catch(function () { });
    });

    window.GTecDownload = Object.freeze({ download: download });
})(window, document);
