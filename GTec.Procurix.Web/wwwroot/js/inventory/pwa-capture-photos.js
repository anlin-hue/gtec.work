(() => {
    const root = document.querySelector('[data-photo-management]');
    if (!root) return;
    const tabs = root.querySelector('[data-capture-tabs]');
    tabs.addEventListener('shown', () => {
        const selected = tabs.querySelector('a.selected');
        if (selected) location.assign(selected.href);
    });

    const search = root.querySelector('[data-capture-search]');
    const scanner = root.querySelector('[data-capture-scanner]');
    let scannerControls;
    let scanGeneration = 0;

    function stopScan() {
        scanGeneration++;
        scannerControls?.stop();
        scannerControls = null;
        if (scanner) scanner.hidden = true;
    }

    search?.querySelector('[data-capture-scan]').addEventListener('click', async () => {
        if (!scanner.hidden) return;
        const status = root.querySelector('[data-capture-scan-status]');
        status.textContent = '';
        scanner.hidden = false;
        const generation = ++scanGeneration;
        try {
            const controls = await window.GTecStockLookupScanner.start('capture-search-video', (code, active) => {
                if (generation !== scanGeneration) return;
                active.stop();
                stopScan();
                if (code && code.length <= 200) {
                    search.elements.q.value = code;
                    search.requestSubmit();
                } else {
                    status.textContent = '找不到可用的條碼，請改用手動搜尋。';
                }
            });
            if (generation === scanGeneration) scannerControls = controls;
            else controls.stop();
        } catch {
            if (generation !== scanGeneration) return;
            stopScan();
            status.textContent = '無法開啟掃描器，請改用手動搜尋。';
        }
    });
    scanner?.querySelector('[data-capture-close-scan]').addEventListener('click', stopScan);
    window.addEventListener('pagehide', stopScan);

    const keyword = search?.elements.namedItem('q');
    if (keyword && !keyword.disabled) {
        const scroller = root.querySelector('[data-pwa-search-results]');
        const results = root.querySelector('[data-capture-results]');
        const sentinel = root.querySelector('[data-capture-sentinel]');
        const retry = root.querySelector('[data-capture-retry]');
        let query;
        let request;
        let page;
        let hasMore;
        const observer = new IntersectionObserver(entries => {
            if (entries.some(entry => entry.isIntersecting)) void load();
        }, { root: scroller, rootMargin: '0px 0px 160px 0px' });

        async function load() {
            if (request || !hasMore) return;
            const current = new AbortController();
            request = current;
            observer.unobserve(sentinel);
            retry.hidden = true;
            sentinel.textContent = '正在載入…';
            const url = new URL(search.dataset.captureSearch, location.href);
            url.search = query.toString();
            url.searchParams.set('page', page);
            try {
                const response = await fetch(url, { signal: current.signal });
                if (!response.ok) throw new Error('Search failed');
                const markup = await response.text();
                if (request !== current) return;
                const template = new DOMParser().parseFromString(markup, 'text/html')
                    .querySelector('template[data-capture-page]');
                if (!template) throw new Error('Missing search results');
                results.append(template.content);
                page++;
                hasMore = template.dataset.hasMore === 'true';
                sentinel.textContent = results.childElementCount ? '' : '找不到符合條件的資料。';
                if (hasMore) observer.observe(sentinel);
            } catch {
                if (request !== current) return;
                sentinel.textContent = '搜尋失敗，請重試。';
                retry.hidden = false;
            } finally {
                if (request === current) request = null;
            }
        }

        function reset() {
            observer.unobserve(sentinel);
            request?.abort();
            request = null;
            query = new URLSearchParams(new FormData(search));
            query.set('q', keyword.value.trim());
            page = 1;
            hasMore = true;
            results.replaceChildren();
            scroller.scrollTop = 0;
            void load();
        }

        search.addEventListener('submit', event => {
            event.preventDefault();
            reset();
        });
        keyword.addEventListener('input', () => {
            if (!keyword.value && query.get('q')) reset();
        });
        retry.addEventListener('click', load);
        window.addEventListener('pagehide', () => {
            observer.disconnect();
            request?.abort();
            request = null;
        });
        window.addEventListener('pageshow', event => {
            if (event.persisted && hasMore && retry.hidden) observer.observe(sentinel);
        });
        reset();
    }

    const warehouse = root.querySelector('[data-capture-warehouse]');
    const warehouseTab = root.querySelector('[data-photo-type="warehouse"]');
    const warehouseKey = 'gtec-pwa-capture-warehouse';
    if (warehouse?.value) sessionStorage.setItem(warehouseKey, warehouse.value);
    if (warehouseTab) {
        const url = new URL(warehouseTab.href);
        const previous = sessionStorage.getItem(warehouseKey);
        if (!url.searchParams.has('warehouseId') && previous && !warehouse) {
            url.searchParams.set('warehouseId', previous);
            warehouseTab.href = url.href;
        }
    }
    warehouse?.addEventListener('change', () => {
        if (warehouse.value) sessionStorage.setItem(warehouseKey, warehouse.value);
        else sessionStorage.removeItem(warehouseKey);
        warehouse.form.requestSubmit();
    });

    const queue = root.querySelector('[data-capture-queue]');
    if (!queue) return;
    const find = name => queue.querySelector('[data-capture-' + name + ']');
    const gallery = () => document.getElementById(queue.dataset.galleryId);
    const camera = find('camera-input');
    const album = find('album-input');
    const list = find('items');
    const status = find('upload-status');
    const leave = document.getElementById('capture-leave');
    const pending = [];
    let saving = false;
    let preparing = false;
    let locked = false;
    let destination;
    let direct;

    const unfinished = () => pending.filter(entry => entry.state !== 'success');
    const hasPending = () => !!direct || unfinished().length > 0;
    const leaveModal = () => window.KTModal.getOrCreateInstance(leave);
    const sourceMaxBytes = 50 * 1024 * 1024;
    camera.accept = album.accept = gallery().dataset.pwaPhotoAccept;

    function update() {
        const owner = gallery();
        const remaining = Number(owner.dataset.pwaPhotoRemaining);
        const disabled = saving || preparing || locked || !owner.dataset.galleryUpload;
        owner.toggleAttribute('data-capture-uploading', saving || preparing);
        find('count').textContent = unfinished().length;
        find('capacity').textContent = '有效照片 ' + owner.dataset.pwaPhotoCount + ' 張，剩餘 ' + remaining + ' 張';
        find('camera').disabled = find('album').disabled = disabled || !!direct || unfinished().length >= remaining;
        find('batch-panel')?.toggleAttribute('hidden', !pending.length);
        find('direct-actions').hidden = direct?.state !== 'failed';
        find('direct-retry').disabled = disabled;
        find('direct-cancel').disabled = saving;
        for (const entry of pending) {
            entry.retry.hidden = entry.state !== 'failed';
            entry.retry.disabled = disabled || !!direct;
            entry.remove.disabled = saving;
            entry.progress.textContent = {
                pending: '待上傳', uploading: '上傳中…', success: '上傳成功', failed: entry.error
            }[entry.state];
        }
    }

    function remove(entry) {
        const i = pending.indexOf(entry);
        if (i < 0) return;
        pending.splice(i, 1);
        URL.revokeObjectURL(entry.previewUrl);
        entry.row.remove();
    }

    function add(file, digest, target) {
        const row = document.createElement('li');
        row.className = 'grid gap-2 min-w-0 rounded-lg border border-border p-3';
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'size-20 overflow-hidden rounded-lg border border-border';
        button.setAttribute('aria-label', '預覽 ' + file.name);
        const image = document.createElement('img');
        image.alt = '';
        image.className = 'size-full object-contain';
        const url = URL.createObjectURL(file);
        image.src = button.dataset.galleryPreview = url;
        button.append(image);
        button.addEventListener('click', () => document.dispatchEvent(
            new CustomEvent('gtec-capture-preview', { detail: button })));
        const progress = document.createElement('p');
        progress.className = 'text-sm break-words';
        const removeButton = document.createElement('button');
        removeButton.type = 'button';
        removeButton.className = 'kt-btn kt-btn-outline kt-btn-sm w-fit';
        removeButton.textContent = '移除';
        const retry = document.createElement('button');
        retry.type = 'button';
        retry.className = 'kt-btn kt-btn-outline kt-btn-sm w-fit';
        retry.dataset.captureAlbumRetry = '';
        retry.textContent = '重試';
        retry.hidden = true;
        removeButton.dataset.captureAlbumRemove = '';
        const entry = { ...target, file, digest, previewUrl: url, row, progress, retry, remove: removeButton, id: crypto.randomUUID(), state: 'pending' };
        retry.addEventListener('click', () => void send(null, [entry]));
        removeButton.addEventListener('click', () => {
            remove(entry);
            if (!pending.length && !direct) status.textContent = '';
            update();
        });
        const actions = document.createElement('div');
        actions.className = 'flex flex-wrap gap-2';
        actions.append(retry, removeButton);
        row.append(button, progress, actions);
        list.append(row);
        pending.push(entry);
        return entry;
    }

    async function compress(file, limit) {
        // Keep animated GIFs intact. Re-encode mobile stills only when advantageous.
        if (file.type === 'image/gif') return file;
        const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
        try {
            const scale = Math.min(1, 1920 / Math.max(bitmap.width, bitmap.height));
            if (scale === 1 && file.size <= Math.min(limit, 2 * 1024 * 1024)) return file;
            const canvas = document.createElement('canvas');
            canvas.width = Math.max(1, Math.round(bitmap.width * scale));
            canvas.height = Math.max(1, Math.round(bitmap.height * scale));
            const context = canvas.getContext('2d');
            context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
            // JPEG cannot represent alpha. PNG/WebP encoding preserves it.
            const blob = await new Promise(resolve => canvas.toBlob(resolve, file.type, 0.86));
            if (!blob || blob.type !== file.type) return file;
            return blob.size < file.size && blob.size <= limit
                ? new File([blob], file.name, { type: blob.type }) : file;
        } finally {
            bitmap.close();
        }
    }

    async function collect(input, fromCamera = false) {
        const files = [...input.files];
        input.value = '';
        if (saving || preparing || locked || direct || !files.length) return;
        const owner = gallery();
        if (!owner.dataset.galleryUpload) return;
        const target = { ownerId: owner.id, url: owner.dataset.galleryUpload, warehouseId: owner.dataset.galleryWarehouse,
            token: owner.querySelector('[name=__RequestVerificationToken]').value };
        preparing = true;
        update();
        const messages = [];
        const batch = [];
        const remaining = Number(owner.dataset.pwaPhotoRemaining);
        const max = Number(owner.dataset.pwaPhotoMaxBytes);
        status.textContent = '正在處理照片…';
        const mime = owner.dataset.pwaPhotoAccept.split(',');
        try {
            for (const file of fromCamera ? files.slice(0, 1) : files) {
                if (!mime.includes(file.type) || file.size <= 0 || file.size > sourceMaxBytes) {
                    messages.push(file.name + '：照片格式或大小不符。');
                    continue;
                }
                try {
                    const digest = [...new Uint8Array(await crypto.subtle.digest('SHA-256', await file.arrayBuffer()))].join(',');
                    if (pending.some(entry => entry.digest === digest)) {
                        messages.push(file.name + '：本次已選取相同照片。');
                        continue;
                    }
                    if (unfinished().length >= remaining) {
                        messages.push('已達可新增照片張數。');
                        break;
                    }
                    const processed = await compress(file, max);
                    if (processed.size > max) {
                        messages.push(file.name + '：壓縮後仍超過照片大小上限。');
                        continue;
                    }
                    if (fromCamera) {
                        direct = { ...target, file: processed, id: crypto.randomUUID(), state: 'pending' };
                    } else {
                        batch.push(add(processed, digest, target));
                    }
                } catch {
                    messages.push(file.name + '：無法讀取照片。');
                }
            }
        } finally {
            preparing = false;
            if (messages.length) status.textContent = messages.join(' ');
            update();
        }
        if (fromCamera && direct) void send(direct);
        else if (batch.length) void send(null, batch, messages);
    }

    async function send(immediate = null, batch = unfinished(), messages = []) {
        const entries = immediate ? [immediate] : batch;
        if (saving || preparing || locked || !entries.length) return;
        if (!navigator.onLine) {
            status.textContent = '離線中。請連線後重試。';
            for (const entry of entries) {
                entry.state = 'failed';
                entry.error = status.textContent;
            }
            update();
            return;
        }
        const owner = gallery();
        if (!owner.dataset.galleryUpload || entries.some(entry => entry.ownerId !== owner.id ||
            entry.url !== owner.dataset.galleryUpload || entry.warehouseId !== owner.dataset.galleryWarehouse)) return;
        saving = true;
        update();
        let count = 0;
        try {
            for (const entry of entries) {
                entry.state = 'uploading';
                count++;
                status.textContent = immediate ? '正在儲存照片…' : '處理 ' + count + '／' + entries.length + ' 張照片…';
                update();
                const data = new FormData();
                data.set('__RequestVerificationToken', entry.token);
                data.set('file', entry.file);
                data.set('caption', '');
                if (entry.warehouseId) data.set('warehouseId', entry.warehouseId);
                data.set('uploadId', entry.id);
                try {
                    const response = await fetch(entry.url, {
                        method: 'POST', credentials: 'same-origin', headers: { Accept: 'application/json' }, body: data
                    });
                    const result = await response.json().catch(() => null);
                    if (!response.ok || response.redirected || !result?.id) {
                        locked = response.redirected || [401, 403, 404, 423].includes(response.status);
                        throw new Error(result?.message || '照片上傳失敗，請重試。');
                    }
                    entry.state = 'success';
                } catch (error) {
                    entry.state = 'failed';
                    entry.error = immediate ? error.message : '上傳失敗：' + error.message;
                    if (locked) {
                        for (const remaining of entries.slice(count)) {
                            remaining.state = 'failed';
                            remaining.error = '權限或採集對象已變更，請重新載入。';
                        }
                        break;
                    }
                }
            }
            if (immediate) {
                if (immediate.state === 'success') {
                    direct = null;
                    status.textContent = '照片已儲存。';
                } else {
                    status.textContent = immediate.error;
                    return;
                }
            } else {
                const saved = entries.filter(entry => entry.state === 'success');
                saved.forEach(remove);
                status.textContent = '成功 ' + saved.length + ' 張，待重試 ' + unfinished().length + ' 張。';
                if (messages.length) status.textContent += ' ' + messages.join(' ');
                if (!saved.length) return;
            }
            let refresh;
            owner.dispatchEvent(new CustomEvent('gtec-capture-refresh', { bubbles: true, detail: {
                complete: operation => { refresh = operation; }
            }}));
            try {
                await refresh;
            } catch {
                status.textContent += ' 無法更新 Gallery，請重新載入確認伺服器狀態。';
            }
        } finally {
            saving = false;
            update();
        }
    }

    find('camera').addEventListener('click', () => camera.click());
    find('album').addEventListener('click', () => album.click());
    camera.addEventListener('change', () => void collect(camera, true));
    find('direct-retry').addEventListener('click', () => { if (direct) void send(direct); });
    find('direct-cancel').addEventListener('click', () => {
        direct = null;
        status.textContent = '已取消這張照片。';
        update();
    });
    album.addEventListener('change', () => void collect(album));
    document.addEventListener('gtec-gallery-refreshed', update);
    document.addEventListener('click', event => {
        const link = event.target.closest?.('a[href]');
        if (!link || link.hasAttribute('download') ||
            (!saving && !preparing && !hasPending())) return;
        const href = new URL(link.href);
        if (href.protocol !== 'http:' && href.protocol !== 'https:') return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (saving || preparing) {
            status.textContent = '照片處理中，請稍候再離開。';
            return;
        }
        destination = href;
        const sidebar = link.closest('#sidebar');
        const drawer = sidebar && window.KTDrawer?.getInstance(sidebar);
        if (drawer?.isOpen()) {
            sidebar.addEventListener('hidden', () => leaveModal().show(), { once: true });
            drawer.hide();
        } else {
            leaveModal().show();
        }
    }, true);
    leave.querySelector('[data-capture-stay-upload]').addEventListener('click', () => {
        leaveModal().hide();
        void send(direct ?? null);
    });
    leave.querySelector('[data-capture-discard]').addEventListener('click', () => {
        direct = null;
        unfinished().forEach(remove);
        if (destination) location.assign(destination);
    });
    window.addEventListener('beforeunload', event => {
        if (!saving && !preparing && !hasPending()) return;
        event.preventDefault();
        event.returnValue = '';
    });
    window.addEventListener('pagehide', () => pending.forEach(entry => URL.revokeObjectURL(entry.previewUrl)));
    update();
})();

