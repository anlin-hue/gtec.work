/* 641: capture only. No AI, draft detail, ledger or balance endpoint is called. */
(() => {
    'use strict';
    const DB_NAME = 'gtec-opening-photo-capture-v1', DB_VERSION = 1;
    const query = new URL(location.href).searchParams;
    const sessionId = Number(query.get('sessionId')) || 0;
    const batchId = Number(query.get('batchId')) || 0;
    const scopeKey = row => row.sessionId > 0 ? 'session:' + row.sessionId : String(row.batchId);
    const currentScope = sessionId > 0 ? 'session:' + sessionId : String(batchId);
    const contextQuery = row => row.sessionId > 0 ? 'sessionId=' + row.sessionId : 'batchId=' + row.batchId;
    const inScope = row => scopeKey(row) === currentScope;
    const captureHref = row => '/Pwa/OpeningCapture/Capture?' + contextQuery(row);
    const el = id => document.getElementById(id);
    const modal = () => window.KTModal ? (window.KTModal.getInstance?.(el('capture-clear-modal')) || new window.KTModal(el('capture-clear-modal'))) : null;
    const statusText = { PendingUpload: '待上傳', PendingRecognition: '待辨識', Recognizing: '辨識中', Recognized: '辨識完成', NeedsReview: '需確認', Imported: '已匯入' };
    let db, metadata, busy = false, saving = false, fatalStorage = false, urls = [], displayed = 50, authPaused = false;
    const guid = () => crypto.randomUUID().replace(/-/g, '');
    function message(text, error = false) { el('capture-message').textContent = text; el('capture-message').className = 'kt-alert ' + (error ? 'kt-alert-danger' : 'kt-alert-info'); }
    function request(req) { return new Promise((resolve, reject) => { req.onsuccess = () => resolve(req.result); req.onerror = () => reject(req.error); }); }
    function openDatabase() {
        return new Promise((resolve, reject) => {
            const req = indexedDB.open(DB_NAME, DB_VERSION);
            req.onupgradeneeded = () => {
                const store = req.result.createObjectStore('photos', { keyPath: 'id' });
                store.createIndex('owner', 'ownerId');
                req.result.createObjectStore('metadata', { keyPath: 'key' });
            };
            req.onsuccess = () => { req.result.onversionchange = () => req.result.close(); resolve(req.result); };
            req.onerror = () => reject(req.error);
            req.onblocked = () => message('本機儲存正在更新，請關閉其他拍照分頁再重新開啟。', true);
        });
    }
    const getMeta = key => request(db.transaction('metadata').objectStore('metadata').get(key));
    function put(store, value) {
        return new Promise((resolve, reject) => {
            const tx = db.transaction(store, 'readwrite'); tx.objectStore(store).put(value);
            tx.oncomplete = () => resolve(); tx.onerror = tx.onabort = () => reject(tx.error || new Error('本機保存失敗'));
        });
    }
    const ownerPhotos = ownerId => request(db.transaction('photos').objectStore('photos').index('owner').getAll(ownerId));
    // One read/write transaction claims or updates a row, including across tabs without Web Locks.
    function mutate(id, edit) {
        return new Promise((resolve, reject) => {
            const tx = db.transaction('photos', 'readwrite'), store = tx.objectStore('photos'); let changed = null;
            const req = store.get(id);
            req.onsuccess = () => { const value = req.result; if (value && edit(value)) { store.put(value); changed = value; } };
            tx.oncomplete = () => resolve(changed); tx.onerror = tx.onabort = () => reject(tx.error || new Error('本機更新失敗'));
        });
    }
    async function context(scope) {
        const abort = new AbortController(), timer = setTimeout(() => abort.abort(), 20000); let response;
        try { response = await fetch('/Pwa/OpeningCapture/Context?' + contextQuery(scope), { cache: 'no-store', credentials: 'same-origin', redirect: 'manual', signal: abort.signal }); } finally { clearTimeout(timer); }
        if (response.status === 401 || response.status === 403 || response.type === 'opaqueredirect') { const error = new Error('登入已失效或沒有權限，請連線後重新登入；照片仍保留。'); error.auth = true; throw error; }
        if (!response.ok) { let text = '無法確認批次；本機照片仍保留。'; try { text = (await response.json()).message || text; } catch {} throw new Error(text); }
        if (!(response.headers.get('content-type') || '').includes('application/json')) { const error = new Error('請重新登入，照片仍保留。'); error.auth = true; throw error; }
        return response.json();
    }
    async function refreshContext() {
        const live = await context({ batchId, sessionId });
        // Never use tokens saved from a previous browser session or another account.
        const { token, tokenField, ...safe } = live;
        metadata = safe;
        if (safe.captureStatuses) Object.assign(statusText, safe.captureStatuses);
        await put('metadata', { key: safe.ownerId + ':' + scopeKey(safe), ...safe, savedAt: Date.now() });
        await put('metadata', { key: 'activeOwner', ownerId: safe.ownerId });
        authPaused = false; return live;
    }
    function applyMetadata() {
        if (!metadata) { el('capture-camera').disabled = true; return; }
        if (metadata.captureUi && metadata.sessionId > 0) {
            document.title = metadata.captureUi.title;
            document.querySelector('h1').textContent = metadata.captureUi.title;
            document.querySelector('h1 + a').textContent = metadata.captureUi.list;
            if (el('capture-help')) el('capture-help').textContent = metadata.captureUi.help;
        }
        el('capture-batch').textContent = metadata.batchCode;
        el('capture-warehouse').textContent = metadata.sessionId > 0 ? metadata.warehouseName : metadata.warehouseCode + ' · ' + metadata.warehouseName;
        el('capture-account').textContent = '照片歸屬採集帳號：' + (metadata.ownerName || metadata.ownerId);
        el('capture-office').href = sessionId > 0 ? '/Pwa/OpeningCapture' : '/Inventory/OpeningImageImport/Index?batchId=' + batchId;
        el('capture-office').classList.toggle('hidden', sessionId > 0);
        el('capture-camera').disabled = fatalStorage || saving || !metadata.canCapture || authPaused;
        el('capture-network').textContent = navigator.onLine ? '連線／上傳時確認' : '離線暫存';
    }
    function text(tag, value, className = '') { const node = document.createElement(tag); node.textContent = value; node.className = className; return node; }
    async function render() {
        applyMetadata(); if (!db || !metadata) return;
        const photos = (await ownerPhotos(metadata.ownerId)).filter(inScope).sort((a, b) => b.capturedAt.localeCompare(a.capturedAt));
        const count = state => photos.filter(x => x.uploadState === state).length;
        el('capture-count').textContent = photos.length + ' 張';
        el('capture-summary').textContent = `待上傳 ${count('Pending')} · 上傳中 ${count('Uploading')} · 已上傳 ${count('Uploaded')} · 上傳失敗 ${count('Failed')}`;
        urls.forEach(URL.revokeObjectURL); urls = []; el('capture-queue').replaceChildren();
        for (const row of photos.slice(0, displayed)) {
            const card = document.createElement('div'); card.className = 'kt-card';
            const body = document.createElement('div'); body.className = 'kt-card-content flex gap-3 p-3';
            if (row.blob) { const image = document.createElement('img'); image.src = URL.createObjectURL(row.uploadBlob || row.blob); urls.push(image.src); image.alt = row.fileName; image.loading = 'lazy'; image.decoding = 'async'; image.style.cssText = 'width:88px;height:88px;object-fit:contain;'; image.className = 'rounded-lg border border-border'; body.append(image); }
            const info = document.createElement('div'); info.className = 'grid gap-2 min-w-0';
            info.append(text('div', row.fileName, 'text-sm font-medium break-all'), text('div', new Date(row.capturedAt).toLocaleString(), 'text-xs text-secondary-foreground'));
            const label = row.uploadState === 'Uploaded' ? '已上傳 · ' + (statusText[row.imageStatus] || row.imageStatus) : row.uploadState === 'Uploading' ? '上傳中' : row.uploadState === 'Failed' ? '上傳失敗 · 待上傳' : '待上傳';
            info.append(text('span', label, 'kt-badge kt-badge-outline'));
            if (row.error) info.append(text('div', row.error, 'text-xs text-destructive'));
            if (row.serverImageId) { const a = text('a', '查看 Server 原圖', 'kt-btn kt-btn-outline kt-btn-sm'); a.href = row.sessionId > 0 ? '/Pwa/OpeningCapture/Image?photoId=' + row.serverImageId : '/Inventory/OpeningImageImport/Image?batchId=' + row.batchId + '&imageId=' + row.serverImageId; a.target = '_blank'; a.rel = 'noopener'; info.append(a); }
            if (row.uploadState !== 'Uploaded' && row.uploadState !== 'Uploading') { const retry = text('button', '重新上傳', 'kt-btn kt-btn-outline kt-btn-sm'); retry.type = 'button'; retry.onclick = () => flush(true).catch(showError); info.append(retry); }
            body.append(info); card.append(body); el('capture-queue').append(card);
        }
        if (!photos.length) el('capture-queue').append(text('p', '尚無本機照片，請開始拍照。', 'text-sm text-secondary-foreground'));
        el('capture-more').classList.toggle('hidden', photos.length <= displayed);
    }
    function showError(error) { message(error.message || '操作失敗，照片仍保留。', true); }
    async function storageInfo() {
        try {
            const estimate = await navigator.storage?.estimate?.();
            el('capture-storage').textContent = estimate ? `本機儲存約 ${Math.round(estimate.usage / 1048576)} MB／${Math.round(estimate.quota / 1048576)} MB。Server 確認後才釋放照片 Binary。請勿清除網站資料或用無痕模式採集。` : '請勿清除網站資料或用無痕模式採集；Server 確認前照片保留本機。';
        } catch {}
    }
    async function capture(file) {
        if (!metadata?.canCapture || saving || authPaused) return;
        saving = true; applyMetadata(); let stored = false, savedPhoto = null;
        try {
            // Persist original bytes before decoding/compression/network. Do not use localStorage.
            const photo = { id: guid(), ownerId: metadata.ownerId, batchId, sessionId, warehouseId: metadata.warehouseId,
                blob: file, uploadBlob: null, capturedAt: new Date().toISOString(), fileName: file.name || 'photo.jpg',
                contentType: file.type, originalBytes: file.size, uploadState: 'Pending', imageStatus: 'PendingUpload',
                attempts: 0, nextAttemptAt: 0, lease: null, leaseUntil: 0, serverImageId: null, error: null };
            await put('photos', photo); stored = true; savedPhoto = photo;
            message('照片已保存於本機，可以繼續拍下一張。');
            navigator.storage?.persist?.().catch(() => {});
            fatalStorage = false;
        } catch (error) {
            fatalStorage = true; message('照片未能保存於本機，請勿離開或清空相機選擇。請先釋放已上傳紀錄或裝置空間，再按「重新上傳待處理照片」重試保存。' + (error.name === 'QuotaExceededError' ? ' 本機儲存空間不足。' : ''), true);
        } finally {
            saving = false; applyMetadata(); await render(); await storageInfo();
            if (stored) { el('capture-file').value = ''; prime(savedPhoto).then(registerSync).then(() => flush()).catch(showError); }
        }
    }
    function uploadName(original, ext) { return (original.replace(/\.[^.]+$/, '').replace(/[\\/]/g, '_').slice(0, 240) || 'photo') + ext; }
    async function registerSync() {
        if (!('serviceWorker' in navigator)) return;
        const registration = await navigator.serviceWorker.getRegistration('/');
        if (registration?.sync) { try { await registration.sync.register('gtec-opening-photo-upload'); } catch {} }
    }
    async function prime(row) {
        try {
            const prepared = await prepareBlob(row);
            await mutate(row.id, value => { if (value.uploadState === 'Uploaded' || value.leaseUntil > Date.now()) return false;
                value.uploadBlob = prepared.blob; value.uploadFileName = prepared.name; return true; });
        } catch(error) {
            await mutate(row.id, value => { if(value.uploadState === 'Uploaded' || value.leaseUntil > Date.now()) return false;
                value.uploadState = 'Failed'; value.error = error.message; return true; });
        }
        await render();
    }
    async function prepareBlob(row) {
        if (row.uploadBlob) return { blob: row.uploadBlob, name: row.uploadFileName };
        if (!row.blob) throw new Error('本機找不到照片 Binary，請保留此紀錄並聯絡管理員。');
        const isPng = row.blob.type === 'image/png' || /\.png$/i.test(row.fileName);
        const isJpeg = row.blob.type === 'image/jpeg' || /\.jpe?g$/i.test(row.fileName);
        if ((isPng || isJpeg) && row.blob.size <= 6 * 1024 * 1024) return { blob: row.blob, name: uploadName(row.fileName, isPng ? '.png' : '.jpg') };
        const url = URL.createObjectURL(row.blob), image = new Image();
        try {
            await new Promise((resolve, reject) => { image.onload = resolve; image.onerror = () => reject(new Error('手機瀏覽器無法轉換此照片；原圖已保留，請改用 JPG／PNG。')); image.src = url; });
            const ratio = Math.min(1, 2400 / Math.max(image.naturalWidth, image.naturalHeight)), canvas = document.createElement('canvas');
            canvas.width = Math.max(1, Math.round(image.naturalWidth * ratio)); canvas.height = Math.max(1, Math.round(image.naturalHeight * ratio));
            const ctx = canvas.getContext('2d'); if (!ctx) throw new Error('無法轉換圖片，原圖仍保留。');
            ctx.fillStyle = '#ffffff'; ctx.fillRect(0, 0, canvas.width, canvas.height); ctx.drawImage(image, 0, 0, canvas.width, canvas.height);
            const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.88));
            if (!blob || blob.size > 6 * 1024 * 1024) throw new Error('照片仍超過 6 MB，原圖已保留，請調整相機解析度後重試。');
            return { blob, name: uploadName(row.fileName, '.jpg') };
        } finally { URL.revokeObjectURL(url); }
    }
    async function uploadOne(row) {
        const lease = guid();
        const claimed = await mutate(row.id, value => {
            if (value.uploadState === 'Uploaded' || value.leaseUntil > Date.now() || value.nextAttemptAt > Date.now()) return false;
            value.lease = lease; value.leaseUntil = Date.now() + 240000; value.uploadState = 'Uploading'; value.attempts++; return true;
        });
        if (!claimed) return;
        await render();
        try {
            let live;
            try { live = await context(row); } catch (error) { if (error.auth) authPaused = true; throw error; }
            if (live.ownerId !== row.ownerId) { authPaused = true; throw new Error('目前登入帳號與採集帳號不同，請切回原帳號；照片未上傳。'); }
            // The server may acknowledge an already committed upload even if the batch is now Posted.
            const prepared = await prepareBlob(claimed);
            const saved = await mutate(row.id, value => { if (value.lease !== lease || value.uploadState === 'Uploaded') return false; value.uploadBlob = prepared.blob; value.uploadFileName = prepared.name; return true; });
            if (!saved) return;
            const form = new FormData();
            form.append(live.tokenField, live.token); form.append('batchId', row.batchId || 0); form.append('sessionId', row.sessionId || 0); form.append('warehouseId', row.warehouseId || 0);
            form.append('ownerId', row.ownerId); form.append('clientUploadId', row.id); form.append('capturedAt', row.capturedAt);
            form.append('file', saved.uploadBlob, saved.uploadFileName);
            const abort = new AbortController(), timer = setTimeout(() => abort.abort(), 90000);
            let response;
            try { response = await fetch('/Pwa/OpeningCapture/Upload', { method: 'POST', body: form, credentials: 'same-origin', redirect: 'manual', signal: abort.signal }); }
            finally { clearTimeout(timer); }
            if (response.status === 401 || response.status === 403 || response.type === 'opaqueredirect') { authPaused = true; throw new Error('登入已失效或帳號權限異動，照片仍保留；請重新登入。'); }
            let result; try { result = await response.json(); } catch { throw new Error('Server 未回傳確認，照片仍保留；請重試。'); }
            if (live.captureStatuses) Object.assign(statusText, live.captureStatuses);
            if (!response.ok || !Number.isInteger(result.imageId) || result.clientUploadId !== row.id || !statusText[result.status]) throw new Error(result.message || 'Server 未確認圖片，照片仍保留。');
            await mutate(row.id, value => {
                if (value.lease !== lease) return false;
                value.uploadState = 'Uploaded'; value.imageStatus = result.status; value.serverImageId = result.imageId;
                value.uploadedAt = new Date().toISOString(); value.error = null; value.lease = null; value.leaseUntil = 0;
                // Release bytes only after server acknowledgement + durable local transaction.
                value.blob = null; value.uploadBlob = null; return true;
            });
        } catch (error) {
            await mutate(row.id, value => { if (value.lease !== lease || value.uploadState === 'Uploaded') return false;
                value.uploadState = 'Failed'; value.imageStatus = 'PendingUpload'; value.error = error.message || '上傳失敗，照片仍保留。';
                value.lease = null; value.leaseUntil = 0; value.nextAttemptAt = Date.now() + Math.min(300000, 15000 * 2 ** Math.min(value.attempts - 1, 4)); return true; });
            if (authPaused) message('登入／帳號需重新確認。照片仍保留，請連線後重新開啟此頁或登入。', true);
        } finally { await render(); await storageInfo(); }
    }
    async function flush(force = false) {
        if (!db || !metadata || busy || !navigator.onLine) return;
        busy = true;
        try {
            if (force) { try { await refreshContext(); } catch(error) { if(error.auth) authPaused = true; throw error; } applyMetadata(); }
            if (authPaused) return;
            const run = async () => {
                const pending = (await ownerPhotos(metadata.ownerId)).filter(x => x.uploadState !== 'Uploaded').sort((a, b) => a.capturedAt.localeCompare(b.capturedAt));
                if (force) for (const row of pending) await mutate(row.id, value => { if (value.uploadState === 'Uploaded' || value.leaseUntil > Date.now()) return false; value.nextAttemptAt = 0; return true; });
                for (const row of pending) { if (!navigator.onLine || authPaused) break; await uploadOne(row); }
            };
            if (navigator.locks) await navigator.locks.request('gtec-opening-photo-upload', { ifAvailable: true }, lock => lock ? run() : undefined);
            else await run();
        } finally { busy = false; await render(); }
    }
    async function clearUploaded() {
        const photos = await ownerPhotos(metadata.ownerId);
        await new Promise((resolve, reject) => {
            const tx = db.transaction('photos', 'readwrite'), store = tx.objectStore('photos');
            photos.filter(x => inScope(x) && x.uploadState === 'Uploaded').forEach(x => store.delete(x.id));
            tx.oncomplete = resolve; tx.onerror = tx.onabort = () => reject(tx.error);
        });
        await render(); await storageInfo();
    }
    async function offlineBatchPicker() {
        const active = await getMeta('activeOwner');
        const saved = await request(db.transaction('metadata').objectStore('metadata').getAll());
        const batches = saved.filter(x => x.ownerId === active?.ownerId && (x.batchId > 0 || x.sessionId > 0));
        el('capture-batch').textContent = '選擇本機已準備的批次';
        el('capture-network').textContent = '離線批次入口';
        el('capture-camera').disabled = true;
        el('capture-retry').disabled = true; el('capture-clear').disabled = true;
        el('capture-office').classList.add('hidden');
        el('capture-queue').replaceChildren();
        for (const info of batches) {
            const a = text('a', info.batchCode + ' · ' + info.warehouseName, 'kt-btn kt-btn-outline');
            a.href = captureHref(info);
            el('capture-queue').append(a);
        }
        message(batches.length ? '請選擇先前在線上準備的批次，繼續離線拍照。' : '尚無本機可用批次，請恢復網路後先選擇 Draft 批次。', !batches.length);
    }
    async function start() {
        
        if (!window.isSecureContext || !window.indexedDB || !crypto.randomUUID) throw new Error('拍照離線功能需要 HTTPS 與支援 IndexedDB 的手機瀏覽器。');
        db = await openDatabase();
        if ((sessionId <= 0 && batchId <= 0) || !Number.isInteger(sessionId) || !Number.isInteger(batchId)) { await offlineBatchPicker(); return; }
        if ('serviceWorker' in navigator) navigator.serviceWorker.register('/service-worker.js?v=057', { scope: '/' }).then(registration => {
            const report = async () => {
                const ready = await caches.match('/pwa/opening-capture/offline.html');
                if (ready) registerSync().catch(() => {});
                el('capture-offline-ready').textContent = ready ? '離線採集頁面已準備完成；此批次仍須先在線上確認一次。' : '離線頁面準備中，請保持連線直到顯示已準備完成。';
            };
            report().catch(() => {});
            const worker = registration.installing || registration.waiting;
            worker?.addEventListener('statechange', () => { if(worker.state === 'activated') report().catch(() => {}); });
        }).catch(() => message('離線頁面尚未就緒，請保持網路連線並重新開啟。', true));
        const active = await getMeta('activeOwner');
        if (active) metadata = await getMeta(active.ownerId + ':' + currentScope);
        if (metadata?.captureStatuses) Object.assign(statusText, metadata.captureStatuses);
        try { await refreshContext(); message(metadata.captureUi ? (metadata.canCapture ? metadata.captureUi.captured : metadata.captureUi.readOnly) : (metadata.canCapture ? '批次已確認，可開始拍照；不會執行 AI。' : '批次已非 Draft 或倉庫停用；本機未上傳照片仍保留，請由辦公室確認。'), !metadata.canCapture); }
        catch (error) {
            if (error.auth) { authPaused = true; message(error.message, true); }
            else if (metadata) message('目前離線或無法確認連線，使用上次確認的批次暫存照片；上傳時會重新確認帳號、倉庫及 Draft 狀態。');
            else throw new Error(metadata?.captureUi?.prepared || '此批次尚未在本機準備完成，請先連線開啟一次，才能離線拍照。');
        }
        await render(); await storageInfo(); registerSync().catch(() => {}); flush().catch(showError);
        setInterval(() => { render().catch(showError); flush().catch(showError); }, 15000);
    }
    el('capture-camera').onclick = () => el('capture-file').click();
    el('capture-file').onchange = () => { const file = el('capture-file').files[0]; if (file) capture(file).catch(showError); };
    el('capture-retry').onclick = () => { const file = el('capture-file').files[0]; if (fatalStorage && file) capture(file).catch(showError); else flush(true).catch(showError); };
    el('capture-more').onclick = () => { displayed += 50; render().catch(showError); };
    el('capture-clear').onclick = () => { const confirmation = modal(); if (confirmation) confirmation.show(); else message('確認視窗未載入，請重新開啟頁面；本機紀錄未清除。', true); };
    el('capture-clear-confirm').onclick = () => { clearUploaded().then(() => modal()?.hide()).catch(showError); };
    window.addEventListener('online', () => { applyMetadata(); flush(true).catch(showError); });
    window.addEventListener('offline', () => { applyMetadata(); message('目前離線，照片會先保存本機，恢復網路後自動補上傳。'); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden) { render().catch(showError); flush().catch(showError); } });
    window.addEventListener('pageshow', () => { if (db) { render().catch(showError); flush().catch(showError); } });
    navigator.serviceWorker?.addEventListener('message', event => { if (event.data?.type === 'gtec-opening-photo-queue') render().catch(showError); });
    start().catch(showError);
})();
