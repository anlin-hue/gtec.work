
(() => {
    'use strict';
    const preview = document.getElementById('gallery-preview');
    const confirm = document.getElementById('gallery-delete');
    if (!preview || !confirm) return;

    const modal = element => window.KTModal.getOrCreateInstance(element);
    const saveButton = confirm.querySelector('[data-gallery-delete-confirm]');
    const busy = new WeakSet();
    const tileSelector = '[data-gallery-tile]';
    let activeTile, pointer, drag, opener, pendingDelete, draggedTile;

    function reveal(tile) {
        if (activeTile !== tile) delete activeTile?.dataset.galleryActive;
        activeTile = tile;
        if (tile) tile.dataset.galleryActive = '';
    }

    function showPreview(trigger) {
        opener = trigger;
        const video = trigger.dataset.galleryContentType?.startsWith('video/');
        const media = preview.querySelector(video ? 'video' : 'img');
        if (!video) media.alt = trigger.getAttribute('aria-label');
        media.hidden = false;
        media.src = trigger.dataset.galleryPreview;
        modal(preview).show();
    }

    preview.addEventListener('shown', () => preview.querySelector('button').focus());
    preview.addEventListener('hidden', () => {
        for (const media of preview.querySelectorAll('img,video')) {
            if (media instanceof HTMLVideoElement) media.pause();
            media.removeAttribute('src');
            media.hidden = true;
        }
        opener?.focus({ preventScroll: true });
        opener = null;
    });
    confirm.addEventListener('shown', () => confirm.querySelector('[data-gallery-delete-confirm] + button').focus());
    confirm.addEventListener('hidden', () => {
        const previous = pendingDelete;
        pendingDelete = null;
        previous?.button.focus({ preventScroll: true });
        if (previous?.accepted) void change(previous.gallery, previous.button, 'delete');
    });
    saveButton.addEventListener('click', () => {
        if (!pendingDelete) return;
        pendingDelete.accepted = true;
        modal(confirm).hide();
    });

    function notice(gallery, message = '') {
        const error = gallery.querySelector('[data-gallery-error]');
        error.textContent = message;
        error.hidden = !message;
    }

    async function request(gallery, url, data) {
        const token = gallery.querySelector('[name=__RequestVerificationToken]')
            || gallery.closest('form')?.querySelector('[name=__RequestVerificationToken]');
        data.set('__RequestVerificationToken', token.value);
        const response = await fetch(url, {
            method: 'POST', credentials: 'same-origin', body: data, headers: { Accept: 'application/json' }
        });
        const result = await response.json().catch(() => null);
        if (!response.ok || response.redirected)
            throw new Error(result?.message || '照片操作失敗，請重新載入後再試。');
        return result;
    }

    async function refresh(gallery) {
        const page = new URL(location.href);
        const response = await fetch(page, { cache: 'no-store', credentials: 'same-origin' });
        if (!response.ok || response.redirected) throw new Error('無法更新照片清單，請重新載入。');
        if (!gallery.isConnected || new URL(location.href).search !== page.search) return null;
        const selected = gallery.querySelector('[data-product-photo-index][aria-pressed="true"]')?.dataset.productPhotoIndex;
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const replacement = html.getElementById(gallery.id);
        if (!replacement) throw new Error('無法更新照片清單，請重新載入。');
        gallery.replaceWith(replacement);
        replacement.dispatchEvent(new CustomEvent('gtec-gallery-refreshed', { bubbles: true, detail: selected }));
        return replacement;
    }

    async function run(gallery, button, url, data, upload = false) {
        if (!url || busy.has(gallery)) return;
        busy.add(gallery);
        const initiallyDisabled = button?.disabled;
        let uploadAccepted = false;
        if (button) button.disabled = true;
        notice(gallery);
        try {
            if (gallery.dataset.galleryWarehouse) data.set('warehouseId', gallery.dataset.galleryWarehouse);
            const result = await request(gallery, url, data);
            const errors = upload && Array.isArray(result) ? result.filter(item => !item.id).map(item => item.error || '上傳失敗') : [];
            if (errors.length && errors.length === result.length) throw new Error(errors.join('；'));
            uploadAccepted = upload;
            const next = await refresh(gallery);
            if (next && errors.length) notice(next, errors.join('；'));
            return { success: true };
        } catch (error) {
            const message = uploadAccepted ? '照片已上傳，請重新載入以查看最新清單。' : error.message;
            if (gallery.isConnected) notice(gallery, message);
            return { success: uploadAccepted, message };
        } finally {
            busy.delete(gallery);
            if (button?.isConnected) button.disabled = initiallyDisabled || uploadAccepted;
        }
    }

    function change(gallery, button, action) {
        const tile = button.closest(tileSelector);
        const data = new FormData();
        data.set('action', gallery.dataset.galleryWarehouse ? action : action === 'primary' ? 'Primary' : 'Delete');
        data.set('photoId', tile.dataset.photoId);
        return run(gallery, button, button.dataset.galleryUrl || gallery.dataset.galleryChange, data);
    }

    function cardAt(event) {
        return document.elementFromPoint(event.clientX, event.clientY)?.closest(tileSelector);
    }

    function reorder(state, target) {
        const { tile, list, gallery } = state;
        if (!target || target === tile || target.parentElement !== list || busy.has(gallery)) return;
        const cards = [...list.children];
        const from = cards.indexOf(tile);
        const to = cards.indexOf(target);
        cards.splice(from, 1);
        cards.splice(to, 0, tile);
        // The DOM keeps server order until the complete, validated request succeeds.
        const data = new FormData();
        data.set('action', gallery.dataset.galleryWarehouse ? 'sort' : 'Sort');
        const ids = cards.map(card => card.dataset.photoId);
        const visible = new Set(ids);
        const order = gallery.dataset.galleryOrder
            ? gallery.dataset.galleryOrder.split(',').map(id => visible.has(id) ? ids.shift() : id)
            : ids;
        for (const id of order) data.append('order', id);
        void run(gallery, null, tile.dataset.gallerySortTarget || gallery.dataset.galleryChange, data);
    }

    function sortingState(handle) {
        const tile = handle.closest(tileSelector);
        const gallery = tile.closest('[data-gallery]');
        if (gallery.dataset.galleryLegacySort || busy.has(gallery)) return null;
        return { tile, gallery, list: tile.parentElement };
    }

    document.addEventListener('pointerdown', event => {
        const tile = event.target.closest?.(tileSelector);
        const touch = event.pointerType !== 'mouse';
        pointer = { tile, touch };
        if (tile) {
            tile.toggleAttribute('data-gallery-touch', touch);
            if (!touch) reveal(null);
        }
        draggedTile = null;
        const handle = event.target.closest?.('[data-photo-sort-handle]')
            || (tile?.dataset.galleryCardSort === 'true' && !event.target.closest?.('[data-gallery-action]') ? tile : null);
        if (!handle || event.button !== 0) return;
        drag = sortingState(handle);
        if (drag) {
            drag.pointerId = event.pointerId;
            drag.tile.dataset.gallerySorting = '';
            event.target.setPointerCapture(event.pointerId);
        }
    });
    document.addEventListener('pointerup', event => {
        if (drag?.pointerId !== event.pointerId) return;
        const state = drag;
        drag = null;
        delete state.tile.dataset.gallerySorting;
        const target = cardAt(event);
        if (target && target !== state.tile && target.parentElement === state.list) {
            draggedTile = state.tile;
            reorder(state, target);
        }
    });
    document.addEventListener('pointercancel', event => {
        if (drag?.pointerId === event.pointerId) {
            delete drag.tile.dataset.gallerySorting;
            drag = null;
        }
        pointer = null;
    });
    document.addEventListener('dragstart', event => {
        const tile = event.target.closest?.(tileSelector);
        if (!tile || tile.closest('[data-gallery]').dataset.galleryLegacySort) return;
        if (drag?.pointerId != null) {
            event.preventDefault();
            return;
        }
        const gallery = tile.closest('[data-gallery]');
        if (!tile.draggable || busy.has(gallery)) {
            event.preventDefault();
            return;
        }
        drag = { tile, gallery, list: tile.parentElement };
        event.dataTransfer.setData('text/plain', tile.dataset.photoId);
        event.dataTransfer.effectAllowed = 'move';
    });
    document.addEventListener('dragover', event => {
        if (drag && !drag.pointerId && event.target.closest?.(tileSelector)?.parentElement === drag.list)
            event.preventDefault();
    });
    document.addEventListener('drop', event => {
        if (!drag || drag.pointerId) return;
        const state = drag;
        drag = null;
        const target = event.target.closest?.(tileSelector);
        if (target?.parentElement !== state.list) return;
        event.preventDefault();
        reorder(state, target);
    });
    document.addEventListener('dragend', () => {
        if (drag?.pointerId == null) drag = null;
    });
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') reveal(null);
        const handle = event.target.closest?.('[data-photo-sort-handle], [data-gallery-card-sort="true"] > [data-gallery-preview]');
        if (!handle || !['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) return;
        const state = sortingState(handle);
        if (!state) return;
        event.preventDefault();
        reorder(state, ['ArrowLeft', 'ArrowUp'].includes(event.key) ? state.tile.previousElementSibling : state.tile.nextElementSibling);
    });

    document.addEventListener('click', event => {
        const gallery = event.target.closest?.('[data-gallery]');
        const tile = event.target.closest?.(tileSelector);
        if (!tile) reveal(null);
        const stage = event.target.closest?.('[data-product-photo-stage]');
        if (stage) {
            if (!event.defaultPrevented) showPreview(stage);
            return;
        }
        if (!gallery) return;
        const browse = event.target.closest?.('[data-gallery-browse]');
        if (browse) {
            if (!busy.has(gallery)) gallery.querySelector('[data-gallery-files]').click();
            return;
        }
        const action = event.target.closest?.('[data-gallery-action]');
        if (action && !busy.has(gallery)) {
            if (action.dataset.galleryAction === 'delete') {
                pendingDelete = { gallery, button: action, accepted: false };
                modal(confirm).show();
            } else void change(gallery, action, 'primary');
            return;
        }
        const trigger = event.target.closest?.('[data-gallery-preview]');
        if (!trigger || (event.detail !== 0 && tile && tile === draggedTile)) return;
        if (trigger.dataset.productPhotoIndex) {
            trigger.dispatchEvent(new Event('gtec-photo-indicator', { bubbles: true }));
        }
        const touch = event.detail !== 0 && (event.pointerType === 'touch' || event.pointerType === 'pen' || (pointer?.tile === tile && pointer.touch));
        if (touch && tile.querySelector('.gtec-gallery-overlay') && activeTile !== tile) {
            reveal(tile);
            return;
        }
        reveal(null);
        if (!trigger.dataset.productPhotoIndex) showPreview(trigger);
    });
    document.addEventListener('gtec-photo-upload', event => {
        const gallery = event.target.closest?.('[data-gallery][data-gallery-upload]');
        if (!gallery || busy.has(gallery)) return;
        const data = new FormData();
        event.detail.files.forEach(file => data.append('files', file));
        event.detail.complete(run(gallery, gallery.querySelector('[data-pwa-photo-add]'), gallery.dataset.galleryUpload, data, true));
    });

    document.addEventListener('change', event => {
        const input = event.target.closest?.('[data-gallery-files]');
        if (!input?.files.length) return;
        const gallery = input.closest('[data-gallery]');
        const data = new FormData();
        for (const file of input.files) data.append('files', file);
        input.value = '';
        void run(gallery, gallery.querySelector('[data-gallery-browse]'), gallery.dataset.galleryUpload, data, true);
    });
})();
