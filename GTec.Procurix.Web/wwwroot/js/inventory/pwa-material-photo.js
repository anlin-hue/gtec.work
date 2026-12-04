(() => {
    function show(frame, ...sources) {
        const photo = frame.querySelector('img');
        const placeholder = frame.querySelector('[data-material-placeholder]');
        const candidates = sources.filter(Boolean);
        const label = frame.parentElement.querySelector(':scope > [data-material-photo-source]');
        let sourceIndex = 0;
        if (!candidates.length) return;
        photo.addEventListener('load', () => {
            placeholder.hidden = true;
            photo.setAttribute('data-photo-ready', '');
            if (label) label.textContent = sourceIndex < Number(frame.dataset.warehousePhotoCount) ? '倉庫實拍' : '物料主檔照片';
        });
        photo.addEventListener('error', () => {
            sourceIndex++;
            const next = candidates.shift();
            if (next) photo.src = next;
            else {
                photo.removeAttribute('data-photo-ready');
                placeholder.hidden = false;
                photo.removeAttribute('src');
            }
        });
        photo.src = candidates.shift();
    }

    window.GTecPwaMaterialPhoto = { show };
    document.querySelectorAll('[data-material-photo][data-photo-src]').forEach(frame =>
        show(frame, ...(frame.dataset.photoSources ? JSON.parse(frame.dataset.photoSources) : [frame.dataset.photoSrc, frame.dataset.photoFallback])));
})();
