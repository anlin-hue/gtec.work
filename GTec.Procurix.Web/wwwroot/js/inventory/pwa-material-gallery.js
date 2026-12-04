(() => {
    const selector = '#pwa-product-gallery';
    const indicator = '[data-product-photo-index]:not([data-product-photo-index=""])';
    const skuPhotos = new WeakMap();
    let gesture;
    let suppressClick;

    function select(gallery, target) {
        if (!gallery || !target) return;
        gallery.querySelectorAll(indicator).forEach(button => button.setAttribute('aria-pressed', String(button === target)));
        const stage = gallery.querySelector('[data-product-photo-stage]');
        const source = target.dataset.galleryPreview;
        if (stage.dataset.galleryPreview !== source) {
            stage.dataset.galleryPreview = source;
            stage.querySelector('img').src = source;
        }
        stage.setAttribute('aria-label', '預覽 ' + target.getAttribute('aria-label'));
    }

    function step(stage, offset) {
        if (stage.dataset.skuPhotoSources) {
            let sequence = skuPhotos.get(stage);
            if (!sequence) {
                sequence = { sources: JSON.parse(stage.dataset.skuPhotoSources), index: 0 };
                skuPhotos.set(stage, sequence);
            }
            if (sequence.sources.length < 2) return false;
            sequence.index = (sequence.index + offset + sequence.sources.length) % sequence.sources.length;
            const url = sequence.sources[sequence.index];
            stage.dataset.galleryPreview = url;
            stage.querySelector('img').src = url;
            return true;
        }
        const gallery = stage.closest(selector);
        const buttons = [...gallery.querySelectorAll(indicator)];
        if (buttons.length < 2) return false;
        const current = buttons.findIndex(button => button.getAttribute('aria-pressed') === 'true');
        select(gallery, buttons[(current + offset + buttons.length) % buttons.length]);
        return true;
    }

    document.addEventListener('gtec-photo-indicator', event => select(event.target.closest(selector), event.target));
    document.addEventListener('gtec-gallery-refreshed', event => {
        if (!event.target.matches(selector) || !event.detail) return;
        const selected = [...event.target.querySelectorAll(indicator)].find(button => button.dataset.productPhotoIndex === event.detail);
        select(event.target, selected);
    });

    document.addEventListener('pointerdown', event => {
        const stage = event.target.closest?.('[data-product-photo-stage]');
        if (!stage || !event.isPrimary || event.button !== 0) return;
        suppressClick = null;
        gesture = { stage, id: event.pointerId, x: event.clientX, y: event.clientY };
        stage.setPointerCapture(event.pointerId);
    });
    document.addEventListener('pointerup', event => {
        if (gesture?.id !== event.pointerId) return;
        const { stage, x, y } = gesture;
        gesture = null;
        const dx = event.clientX - x;
        const dy = event.clientY - y;
        if (Math.abs(dx) > 36 && Math.abs(dx) > Math.abs(dy) && step(stage, dx < 0 ? 1 : -1))
            suppressClick = stage;
    });
    document.addEventListener('pointercancel', () => { gesture = null; });
    document.addEventListener('click', event => {
        if (event.detail && suppressClick && suppressClick.contains(event.target)) {
            event.preventDefault();
            suppressClick = null;
        }
    }, true);
    document.addEventListener('keydown', event => {
        const stage = event.target.closest?.('[data-product-photo-stage]');
        if (stage && ['ArrowLeft', 'ArrowRight'].includes(event.key) && step(stage, event.key === 'ArrowLeft' ? -1 : 1))
            event.preventDefault();
    });
})();
