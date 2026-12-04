(() => {
    const form = document.getElementById('warehouse-photo-manager');
    if (!form) return;

    const gallery = form.querySelector('[data-warehouse-gallery]');
    const photoPreview = document.querySelector('#warehouse-photo-preview img');
    const previewUnavailable = document.querySelector('[data-preview-unavailable]');

    function markUnavailable(img) {
        const button = img.closest('[data-photo-preview]');
        if (!button) return;
        button.hidden = true;
        button.closest('[data-warehouse-saved]').querySelector('[data-photo-unavailable]').hidden = false;
    }

    function checkThumbnails() {
        gallery.querySelectorAll('[data-photo-preview] img').forEach(img => {
            if (img.complete && !img.naturalWidth) markUnavailable(img);
        });
    }

    gallery.addEventListener('error', event => markUnavailable(event.target), true);
    photoPreview?.addEventListener('error', () => {
        photoPreview.hidden = true;
        previewUnavailable.hidden = false;
    });
    checkThumbnails();
    gallery.addEventListener('click', event => {
        const button = event.target.closest('[data-photo-preview]');
        if (!button) return;
        if (!photoPreview || button.hidden) return;
        previewUnavailable.hidden = true;
        photoPreview.hidden = false;
        photoPreview.src = button.dataset.photoPreview;
        document.getElementById('warehouse-photo-preview-open').click();
    });

    const status = form.querySelector('[data-warehouse-status]');
    if (!status) return;
    const input = document.getElementById('warehouse-photo-files');
    const inline = form.querySelector('[data-warehouse-inline-upload]');
    const uploadButtons = inline
        ? inline.querySelectorAll('button')
        : document.querySelectorAll('#warehouse-photo-actions [data-warehouse-camera], #warehouse-photo-actions [data-warehouse-files]');
    const token = form.elements.__RequestVerificationToken.value;
    let busy = false;
    let staleGallery = false;
    const validPhoto = file => ['image/jpeg', 'image/png', 'image/webp'].includes(file.type) && file.size > 0 && file.size <= 10485760;

    function count() {
        return gallery.querySelectorAll('[data-warehouse-saved]').length;
    }

    function render() {
        const add = gallery.querySelector('[data-photo-add]');
        if (add) add.disabled = busy || staleGallery;
        const full = count() >= 5;
        if (inline) inline.hidden = full;
        uploadButtons.forEach(button => { button.disabled = busy || staleGallery || full; });
        form.querySelectorAll('[data-photo-action]').forEach(button => {
            if (!('initialDisabled' in button.dataset)) button.dataset.initialDisabled = String(button.disabled);
            button.disabled = busy || staleGallery || button.dataset.initialDisabled === 'true';
        });
        form.setAttribute('aria-busy', String(busy));
    }

    function bindInlineUpload() {
        const dropzone = inline.querySelector('[data-warehouse-dropzone]');
        const cameraInput = document.getElementById('warehouse-photo-camera-file');

        function submitFiles(files) {
            if (!files.length || busy || staleGallery) return;
            if (files.length > 5 - count()) {
                status.textContent = '已達五張上限，請減少選取的照片。';
                return;
            }
            const invalid = files.find(file => !validPhoto(file));
            if (invalid) {
                status.textContent = `${invalid.name} 格式或大小不符。`;
                return;
            }
            void upload(files);
        }

        inline.querySelector('[data-warehouse-inline-browse]').addEventListener('click', () => input.click());
        inline.querySelector('[data-warehouse-inline-camera]').addEventListener('click', () => cameraInput.click());
        for (const picker of [input, cameraInput]) {
            picker.addEventListener('change', () => {
                const files = [...picker.files];
                picker.value = '';
                submitFiles(files);
            });
        }
        dropzone.addEventListener('click', event => {
            if (!event.target.closest('button') && !busy && !staleGallery) input.click();
        });
        dropzone.addEventListener('dragover', event => {
            if (!event.dataTransfer.types.includes('Files')) return;
            event.preventDefault();
            event.dataTransfer.dropEffect = busy || staleGallery ? 'none' : 'copy';
            dropzone.classList.toggle('dz-drag-hover', event.dataTransfer.dropEffect === 'copy');
        });
        dropzone.addEventListener('dragleave', event => {
            if (!dropzone.contains(event.relatedTarget)) dropzone.classList.remove('dz-drag-hover');
        });
        dropzone.addEventListener('drop', event => {
            event.preventDefault();
            dropzone.classList.remove('dz-drag-hover');
            submitFiles([...event.dataTransfer.files]);
        });
    }

    function bindModalUpload() {
        const modal = document.getElementById('warehouse-camera-modal');
        const actionModal = document.getElementById('warehouse-photo-actions');
        const closeActions = actionModal.querySelector('[data-kt-modal-dismiss]');
        const uploadModal = document.getElementById('warehouse-upload-preview');
        const uploadList = uploadModal.querySelector('[data-upload-preview-list]');
        const video = modal.querySelector('video');
        const canvas = modal.querySelector('canvas');
        const capture = modal.querySelector('[data-camera-capture]');
        const retake = modal.querySelector('[data-camera-retake]');
        const use = modal.querySelector('[data-camera-use]');
        const cameraStatus = modal.querySelector('[data-camera-status]');
        const camera = actionModal.querySelector('[data-warehouse-camera]');
        const browse = actionModal.querySelector('[data-warehouse-files]');
        const pending = [];
        let stream;
        let generation = 0;
        let nextAction;


        function clearPending() {
            pending.splice(0).forEach(entry => URL.revokeObjectURL(entry.url));
            uploadList.replaceChildren();
        }

        function stop() {
            ++generation;
            stream?.getTracks().forEach(track => track.stop());
            stream = null;
            video.srcObject = null;
            capture.disabled = true;
        }

        async function startCamera() {
            stop();
            const request = generation;
            canvas.hidden = retake.hidden = use.hidden = true;
            video.hidden = capture.hidden = false;
            cameraStatus.textContent = '正在開啟相機…';
            try {
                if (!navigator.mediaDevices?.getUserMedia) throw new Error('此環境不支援相機。');
                const selected = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' } }, audio: false });
                if (request !== generation) { selected.getTracks().forEach(track => track.stop()); return; }
                stream = selected;
                video.srcObject = selected;
                await video.play();
                if (request !== generation) return;
                capture.disabled = false;
                cameraStatus.textContent = '';
            } catch (error) {
                if (request !== generation) return;
                stop();
                const reason = error.name === 'NotAllowedError' ? '相機權限遭拒。'
                    : error.name === 'NotFoundError' ? '找不到相機。' : '無法開啟相機。';
                cameraStatus.textContent = reason + ' 可改用「從裝置選取照片」。';
            }
        }

        gallery.addEventListener('click', event => {
            if (!event.target.closest('[data-photo-add]') || busy || staleGallery) return;
            document.getElementById('warehouse-photo-actions-open').click();
        });
        actionModal.addEventListener('hidden', () => {
            const action = nextAction;
            nextAction = null;
            if (action === 'camera') {
                document.getElementById('warehouse-camera-open').click();
                startCamera();
            } else if (pending.length) {
                document.getElementById('warehouse-upload-preview-open').click();
            }
        });
        camera.addEventListener('click', () => {
            nextAction = 'camera';
            closeActions.click();
        });
        modal.querySelectorAll('[data-kt-modal-dismiss]').forEach(button => button.addEventListener('click', stop));
        const closeObserver = new MutationObserver(() => {
            if (getComputedStyle(modal).display === 'none') stop();
        });
        closeObserver.observe(modal, { attributes: true, attributeFilter: ['class', 'style'] });
        window.addEventListener('pagehide', stop);
        document.addEventListener('visibilitychange', () => { if (document.hidden) stop(); });
        capture.addEventListener('click', () => {
            if (!video.videoWidth) return;
            const scale = Math.min(1, 1920 / Math.max(video.videoWidth, video.videoHeight));
            canvas.width = Math.round(video.videoWidth * scale);
            canvas.height = Math.round(video.videoHeight * scale);
            canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
            stop();
            video.hidden = capture.hidden = true;
            canvas.hidden = retake.hidden = use.hidden = false;
        });
        retake.addEventListener('click', startCamera);
        use.addEventListener('click', () => {
            if (busy || use.disabled) return;
            const request = generation;
            use.disabled = true;
            canvas.toBlob(blob => {
                use.disabled = false;
                if (request !== generation) return;
                if (!blob) {
                    cameraStatus.textContent = '無法產生照片，請重新拍攝。';
                    return;
                }
                modal.querySelector('[data-kt-modal-dismiss]').click();
                upload([new File([blob], `warehouse-photo-${Date.now()}.jpg`, { type: 'image/jpeg' })]);
            }, 'image/jpeg', 0.9);
        });

        browse.addEventListener('click', () => {
            closeActions.click();
            input.click();
        });
        input.addEventListener('change', () => {
            clearPending();
            const messages = [];
            for (const file of input.files) {
                if (count() + pending.length >= 5) {
                    messages.push('已達五張上限。');
                    break;
                }
                if (!validPhoto(file)) {
                    messages.push(`${file.name} 格式或大小不符。`);
                    continue;
                }
                const url = URL.createObjectURL(file);
                pending.push({ file, url });
                const row = document.createElement('li');
                row.className = 'flex items-center gap-3 text-sm';
                const image = document.createElement('img');
                image.className = 'size-12 shrink-0 rounded-lg object-cover';
                image.src = url;
                image.alt = '';
                const label = document.createElement('span');
                label.className = 'min-w-0 break-all';
                label.textContent = file.name;
                row.append(image, label);
                uploadList.append(row);
            }
            input.value = '';
            status.textContent = messages.join(' ');
            if (pending.length && getComputedStyle(actionModal).display === 'none') {
                document.getElementById('warehouse-upload-preview-open').click();
            }
        });

        new MutationObserver(() => {
            if (getComputedStyle(uploadModal).display === 'none') clearPending();
        }).observe(uploadModal, { attributes: true, attributeFilter: ['class', 'style'] });
        window.addEventListener('pagehide', clearPending);

        uploadModal.querySelector('[data-upload-confirm]').addEventListener('click', () => {
            if (busy || !pending.length) return;
            const files = pending.map(entry => entry.file);
            clearPending();
            uploadModal.querySelector('[data-kt-modal-dismiss]').click();
            upload(files);
        });

    }

    async function send(url, data) {
        data.set('__RequestVerificationToken', token);
        const response = await fetch(url, { method: 'POST', body: data, headers: { Accept: 'application/json' } });
        const result = await response.json().catch(() => null);
        if (!response.ok) throw new Error(result?.message || '操作失敗，請確認權限或重新載入。');
        return result;
    }

    async function refreshGallery() {
        staleGallery = true;
        const response = await fetch(location.href, { cache: 'no-store' });
        if (!response.ok) throw new Error('無法重新整理照片，請重新載入頁面。');
        const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
        const updated = doc.querySelector('#warehouse-photo-manager [data-warehouse-gallery]');
        if (!updated) throw new Error('無法重新整理照片，請重新載入頁面。');
        gallery.replaceChildren(...updated.childNodes);
        checkThumbnails();
        staleGallery = false;
    }

    async function upload(files) {
        if (busy || staleGallery) return;
        busy = true;
        status.textContent = '正在儲存照片…';
        render();
        try {
            const body = new FormData();
            files.forEach(file => body.append('files', file));
            const results = await send(form.action, body);
            if (!Array.isArray(results) || results.length !== files.length) throw new Error('無法確認儲存結果，請重新載入。');
            const failures = results.filter(item => !item.id);
            if (failures.length !== files.length) await refreshGallery();
            status.textContent = failures.length
                ? `已儲存 ${files.length - failures.length} 張，${failures.length} 張失敗。` +
                    failures.map(item => `${files[item.index].name}：${item.error}`).join(' ')
                : `已儲存 ${files.length} 張。`;
        } catch (error) {
            status.textContent = error.message;
        } finally {
            busy = false;
            render();
        }
    }

    const deleteModal = document.getElementById('warehouse-photo-delete');
    let pendingDelete;
    deleteModal.querySelector('[data-photo-delete-confirm]').addEventListener('click', async () => {
        if (!pendingDelete || busy || staleGallery) return;
        const body = new FormData();
        body.set('photoId', pendingDelete);
        body.set('action', 'delete');
        pendingDelete = null;
        deleteModal.querySelector('[data-kt-modal-dismiss]').click();
        busy = true;
        render();
        try { await send(form.dataset.changeUrl, body); await refreshGallery(); }
        catch (error) { status.textContent = error.message; }
        finally { busy = false; render(); }
    });

    form.addEventListener('submit', event => event.preventDefault());
    form.addEventListener('click', async event => {
        const button = event.target.closest('[data-photo-action]');
        if (!button || busy) return;
        const id = button.closest('[data-warehouse-saved]').dataset.warehouseSaved;
        const action = button.dataset.photoAction;
        if (action === 'delete') {
            pendingDelete = id;
            document.getElementById('warehouse-photo-delete-open').click();
            return;
        }
        const body = new FormData();
        body.set('photoId', id);
        if (action === 'up' || action === 'down') {
            const order = [...form.querySelectorAll('[data-warehouse-saved]')].map(row => row.dataset.warehouseSaved);
            const index = order.indexOf(id);
            const target = index + (action === 'up' ? -1 : 1);
            if (target < 0 || target >= order.length) return;
            [order[index], order[target]] = [order[target], order[index]];
            body.set('action', 'sort');
            order.forEach(value => body.append('order', value));
        } else body.set('action', action);
        busy = true;
        render();
        try { await send(form.dataset.changeUrl, body); await refreshGallery(); }
        catch (error) { status.textContent = error.message; }
        finally { busy = false; render(); }
    });
    if (inline) bindInlineUpload();
    else bindModalUpload();
    render();
})();
