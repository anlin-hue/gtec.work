/* Best-effort Background Sync for the SAME IndexedDB upload queue; no AI execution. */
(() => {
    'use strict';
    function open() {
        return new Promise((resolve, reject) => {
            const r = indexedDB.open('gtec-opening-photo-capture-v1', 1);
            r.onupgradeneeded = () => { const photos = r.result.createObjectStore('photos', { keyPath: 'id' }); photos.createIndex('owner', 'ownerId'); r.result.createObjectStore('metadata', { keyPath: 'key' }); };
            r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error);
        });
    }
    const read = r => new Promise((resolve, reject) => { r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error); });
    function edit(db, id, update) {
        return new Promise((resolve, reject) => {
            let changed = null; const tx = db.transaction('photos', 'readwrite'), store = tx.objectStore('photos'), r = store.get(id);
            r.onsuccess = () => { if (r.result && update(r.result)) { changed = r.result; store.put(changed); } };
            tx.oncomplete = () => resolve(changed); tx.onabort = tx.onerror = () => reject(tx.error);
        });
    }
    async function send(db, row) {
        const lease = crypto.randomUUID();
        const claimed = await edit(db, row.id, value => {
            if (value.uploadState === 'Uploaded' || value.leaseUntil > Date.now() || value.nextAttemptAt > Date.now()) return false;
            value.lease = lease; value.leaseUntil = Date.now() + 240000; value.uploadState = 'Uploading'; value.attempts++; return true;
        });
        if (!claimed) return false;
        try {
            // Large/unsupported originals are normalized by the capture page, never discarded by this worker.
            if (!claimed.uploadBlob || !claimed.uploadFileName) throw new Error('請開啟拍照頁完成圖片準備，再自動補上傳；原圖仍保留。');
            const abort = new AbortController(), timer = setTimeout(() => abort.abort(), 90000); let result;
            try {
                const contextResponse = await fetch('/Pwa/OpeningCapture/Context?' + (row.sessionId > 0 ? 'sessionId=' + row.sessionId : 'batchId=' + row.batchId), { credentials: 'same-origin', cache: 'no-store', redirect: 'manual', signal: abort.signal });
                if (!contextResponse.ok || !(contextResponse.headers.get('content-type') || '').includes('application/json')) throw new Error('請重新開啟拍照頁確認登入／批次，照片仍保留。');
                const live = await contextResponse.json();
                if (live.ownerId !== row.ownerId) throw new Error('登入帳號與採集帳號不同，請切回原帳號，照片仍保留。');
                const form = new FormData(); form.append(live.tokenField, live.token);
                for (const [key, value] of Object.entries({ batchId: row.batchId || 0, sessionId: row.sessionId || 0, warehouseId: row.warehouseId || 0, ownerId: row.ownerId, clientUploadId: row.id, capturedAt: row.capturedAt })) form.append(key, value);
                form.append('file', claimed.uploadBlob, claimed.uploadFileName);
                const response = await fetch('/Pwa/OpeningCapture/Upload', { method: 'POST', body: form, credentials: 'same-origin', redirect: 'manual', signal: abort.signal });
                result = await response.json();
                if (!response.ok || !Number.isInteger(result.imageId) || result.clientUploadId !== row.id || !(row.sessionId > 0 ? Object.keys(live.captureStatuses || {}) : ['PendingRecognition','Recognizing','Recognized','NeedsReview','Imported']).includes(result.status)) throw new Error(result.message || 'Server 未確認照片，原圖仍保留。');
            } finally { clearTimeout(timer); }
            await edit(db, row.id, value => { if (value.lease !== lease) return false;
                value.uploadState = 'Uploaded'; value.imageStatus = result.status; value.serverImageId = result.imageId; value.uploadedAt = new Date().toISOString();
                value.blob = null; value.uploadBlob = null; value.error = null; value.lease = null; value.leaseUntil = 0; return true; });
            return true;
        } catch(error) {
            await edit(db, row.id, value => { if (value.lease !== lease || value.uploadState === 'Uploaded') return false;
                value.uploadState = 'Failed'; value.imageStatus = 'PendingUpload'; value.error = error.message || '背景上傳未完成，照片仍保留。';
                value.lease = null; value.leaseUntil = 0; value.nextAttemptAt = Date.now() + Math.min(300000, 15000 * 2 ** Math.min(value.attempts - 1, 4)); return true; });
            return false;
        }
    }
    self.addEventListener('sync', event => {
        if (event.tag !== 'gtec-opening-photo-upload') return;
        event.waitUntil((async () => {
            const db = await open(); let remaining = false;
            try {
                const active = await read(db.transaction('metadata').objectStore('metadata').get('activeOwner'));
                if (!active) return;
                const rows = await read(db.transaction('photos').objectStore('photos').index('owner').getAll(active.ownerId));
                for (const row of rows.filter(x => x.uploadState !== 'Uploaded').sort((a, b) => a.capturedAt.localeCompare(b.capturedAt))) {
                    if (!await send(db, row)) remaining = true;
                }
            } finally {
                db.close();
                const windows = await self.clients.matchAll({ type: 'window' });
                windows.forEach(client => client.postMessage({ type: 'gtec-opening-photo-queue' }));
            }
            // Let the browser schedule retry. There is no guarantee when a suspended PWA will be awakened.
            if (remaining) throw new Error('Opening photo queue still has pending uploads.');
        })());
    });
})();
