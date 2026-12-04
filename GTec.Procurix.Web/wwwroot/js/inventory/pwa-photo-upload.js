(() => {
    const dialog = document.getElementById('pwa-photo-upload');
    if (!dialog) return;
    const modal = () => window.KTModal.getOrCreateInstance(dialog);
    const select = name => dialog.querySelector(name);
    const camera = select('[data-warehouse-camera]');
    const browse = select('[data-warehouse-files]');
    const input = select('[data-pwa-photo-input]');
    const status = select('[data-camera-status]');
    const list = select('[data-upload-preview-list]');
    const capture = select('[data-camera-capture]');
    const retake = select('[data-camera-retake]');
    const use = select('[data-camera-use]');
    const submit = select('[data-upload-confirm]');
    const video = select('video');
    const canvas = select('canvas');
    let opener;
    let owner;
    let pending = [];
    let stream;
    let generation = 0;
    let saving = false;

    function stop() {
        generation++;
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        video.srcObject = null;
        capture.disabled = true;
    }

    function resetCamera() {
        stop();
        video.hidden = canvas.hidden = capture.hidden = retake.hidden = use.hidden = true;
        use.disabled = false;
    }

    function clearPending() {
        pending.forEach(({ url }) => URL.revokeObjectURL(url));
        pending = [];
        list.replaceChildren();
        submit.hidden = true;
    }

    async function startCamera() {
        if (saving) return;
        clearPending();
        resetCamera();
        const request = generation;
        video.hidden = capture.hidden = false;
        status.textContent = '正在開啟相機…';
        try {
            if (!navigator.mediaDevices?.getUserMedia) throw new Error();
            const selected = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: { ideal: 'environment' } }, audio: false
            });
            if (request !== generation) {
                selected.getTracks().forEach(track => track.stop());
                return;
            }
            stream = selected;
            video.srcObject = stream;
            await video.play();
            if (request !== generation) return;
            capture.disabled = false;
            status.textContent = '';
        } catch (error) {
            if (request !== generation) return;
            resetCamera();
            status.textContent = (error.name === 'NotAllowedError' ? '相機權限遭拒。' : '無法開啟相機。')
                + ' 可改用「從裝置選取照片」。';
        }
    }

    function preview(files) {
        resetCamera();
        clearPending();
        if (!owner || !files.length) return;
        const available = owner.dataset.pwaPhotoRemaining ?? 5 - owner.querySelectorAll('[data-warehouse-saved]').length;
        const limit = Number(owner.dataset.pwaPhotoMaxBytes || 10485760);
        if (files.length > Number(available)) {
            status.textContent = '選取的照片超過可上傳張數，請重新選取。';
            return;
        }
        const allowed = input.accept.split(',');
        const invalid = files.find(file => !allowed.includes(file.type) || !file.size || file.size > limit);
        if (invalid) {
            status.textContent = invalid.name + ' 格式或大小不符。';
            return;
        }
        for (const file of files) {
            const url = URL.createObjectURL(file);
            pending.push({ file, url });
            const row = document.createElement('li');
            row.className = 'flex items-center gap-3 text-sm';
            const image = document.createElement('img');
            image.className = 'size-12 shrink-0 rounded-lg object-cover';
            image.src = url;
            image.alt = '';
            const name = document.createElement('span');
            name.className = 'min-w-0 break-all';
            name.textContent = file.name;
            row.append(image, name);
            list.append(row);
        }
        status.textContent = '請確認要上傳的照片。';
        submit.hidden = false;
        submit.focus({ preventScroll: true });
    }

    document.addEventListener('click', event => {
        const button = event.target.closest?.('[data-pwa-photo-add]');
        if (!button || saving || !dialog.isConnected) return;
        owner = button.closest('[data-gallery], #warehouse-photo-manager');
        if (!owner) return;
        opener = button;
        input.accept = owner.dataset.pwaPhotoAccept || 'image/jpeg,image/png,image/webp';
        modal().show();
    });

    dialog.addEventListener('shown', () => camera.focus());
    dialog.addEventListener('hidden', () => {
        resetCamera();
        clearPending();
        input.value = '';
        status.textContent = '';
        (opener?.isConnected ? opener : document.getElementById(owner?.id)?.querySelector('[data-pwa-photo-add]'))
            ?.focus({ preventScroll: true });
        opener = null;
        owner = null;
    });
    window.addEventListener('pagehide', () => { resetCamera(); clearPending(); });
    document.addEventListener('visibilitychange', () => { if (document.hidden && video.srcObject) resetCamera(); });
    camera.addEventListener('click', startCamera);
    retake.addEventListener('click', startCamera);
    browse.addEventListener('click', () => {
        resetCamera();
        input.click();
    });
    input.addEventListener('change', () => {
        const files = [...input.files];
        input.value = '';
        if (owner && !saving) preview(files);
    });
    capture.addEventListener('click', () => {
        if (!video.videoWidth) return;
        const scale = Math.min(1, 1920 / Math.max(video.videoWidth, video.videoHeight));
        canvas.width = Math.round(video.videoWidth * scale);
        canvas.height = Math.round(video.videoHeight * scale);
        canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
        stop();
        video.hidden = capture.hidden = true;
        canvas.hidden = retake.hidden = use.hidden = false;
        use.focus();
    });
    use.addEventListener('click', () => {
        if (use.disabled || saving) return;
        const request = generation;
        use.disabled = true;
        canvas.toBlob(blob => {
            if (request !== generation) return;
            use.disabled = false;
            if (blob) preview([new File([blob], 'photo-' + Date.now() + '.jpg', { type: 'image/jpeg' })]);
            else status.textContent = '無法產生照片，請重新拍攝。';
        }, 'image/jpeg', 0.9);
    });
    submit.addEventListener('click', async () => {
        if (saving || !owner || !pending.length) return;
        saving = true;
        camera.disabled = browse.disabled = submit.disabled = true;
        status.textContent = '正在上傳照片…';
        try {
            let result;
            owner.dispatchEvent(new CustomEvent('gtec-photo-upload', { bubbles: true, detail: {
                files: pending.map(entry => entry.file),
                complete: operation => { result = operation; }
            } }));
            const outcome = await result;
            if (owner && outcome?.success) modal().hide();
            else if (owner) status.textContent = outcome?.message || '照片未上傳，請重試。';
        } catch (error) {
            if (owner) status.textContent = error.message;
        } finally {
            saving = camera.disabled = browse.disabled = submit.disabled = false;
        }
    });
})();
