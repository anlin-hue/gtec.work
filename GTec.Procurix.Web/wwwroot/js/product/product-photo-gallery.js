(() => {
    const boot = document.getElementById('product-photo-boot');
    if (!boot) return;
    const { model: m, noPhoto } = JSON.parse(boot.textContent);
    const node = (tag, className) => Object.assign(document.createElement(tag), { className });
    const openPhoto = document.querySelector('[data-item-photo-open]');
    if (!openPhoto) return;

    const gallery = openPhoto.closest('[data-item-gallery]');
    const status = gallery.querySelector('[data-item-photo-status]');
    const thumbnails = gallery.querySelector('[data-item-thumbnails]');
    const main = openPhoto.querySelector('[data-item-main]');
    const preview = document.querySelector('[data-item-preview]');
    const previous = document.querySelector('[data-item-prev]');
    const next = document.querySelector('[data-item-next]');
    const objectUrls = new Set();
    const abortPhotos = new AbortController();
    let readable = [];
    let index = 0;

    async function loadPhoto(photo) {
        let url;
        try {
            const response = await fetch(photo.url, { credentials: 'same-origin', cache: 'no-store', signal: abortPhotos.signal });
            if (!response.ok || response.redirected || !response.headers.get('Content-Type')?.startsWith('image/')) return null;
            url = URL.createObjectURL(await response.blob());
            objectUrls.add(url);
            const image = new Image();
            image.src = url;
            await image.decode();
            return { ...photo, url };
        } catch {
            if (url) { URL.revokeObjectURL(url); objectUrls.delete(url); }
            return null;
        }
    }

    function showPhoto(selected) {
        index = (selected + readable.length) % readable.length;
        const photo = readable[index];
        for (const image of [main, preview]) {
            image.src = photo.url;
            image.alt = photo.caption;
        }
        [...thumbnails.children].forEach((el, i) => {
            el.setAttribute('aria-pressed', String(i === index));
            const start = Math.min(Math.floor(index / 4) * 4, Math.max(0, readable.length - 4));
            el.hidden = i < start || i >= start + 4;
        });
    }

    async function initGallery() {
        readable = (await Promise.all(m.photos.map(loadPhoto))).filter(Boolean);
        if (abortPhotos.signal.aborted) return;
        if (readable.length === 0) {
            status.querySelector('span').textContent = noPhoto;
        } else {
            if (readable.length > 1) {
                readable.forEach((photo, i) => {
                    const button = node('button', 'gtec-item-thumbnail rounded-lg border border-border');
                    button.type = 'button';
                    button.dataset.itemPhoto = String(i);
                    button.setAttribute('aria-label', photo.caption || String(i + 1));
                    const image = new Image(48, 48);
                    image.src = photo.url;
                    image.alt = '';
                    button.append(image);
                    button.addEventListener('click', () => showPhoto(i));
                    thumbnails.append(button);
                });
                thumbnails.hidden = previous.hidden = next.hidden = false;
                previous.addEventListener('click', () => showPhoto(index - 1));
                next.addEventListener('click', () => showPhoto(index + 1));
            }
            showPhoto(0);
            status.hidden = true;
            openPhoto.hidden = false;
        }
        gallery.setAttribute('aria-busy', 'false');
    }

    window.addEventListener('pagehide', event => {
        if (event.persisted) return;
        abortPhotos.abort();
        objectUrls.forEach(url => URL.revokeObjectURL(url));
    });
    const dialog = document.getElementById('item-photo-preview');
    dialog.addEventListener('shown', () => dialog.querySelector('[data-kt-modal-dismiss]').focus());
    dialog.addEventListener('hidden', () => openPhoto.focus({ preventScroll: true }));
    void initGallery();
})();
