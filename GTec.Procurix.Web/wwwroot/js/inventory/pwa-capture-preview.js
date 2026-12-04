(() => {
    const dialog = document.getElementById('gallery-preview');
    const preview = dialog?.querySelector('[data-capture-preview]');
    if (!preview) return;

    const find = selector => preview.querySelector(selector);
    const carousel = find('[data-kt-carousel]');
    const viewport = find('[data-kt-carousel-viewport]');
    const arrows = [...carousel.querySelectorAll('[data-kt-carousel-prev], [data-kt-carousel-next]')];
    const editor = find('[data-capture-caption-editor]');
    const caption = editor.elements.caption;
    const actions = find('[data-capture-preview-actions]');
    const confirm = find('[data-capture-delete-confirmation]');
    const discard = find('[data-capture-caption-discard]');
    const simple = dialog.querySelector('[data-simple-gallery-preview]');
    const message = find('[data-capture-preview-error]');
    const modal = () => window.KTModal.getOrCreateInstance(dialog);
    let owner, opener, instance, index, sending, committed, loading, afterDiscard, touchStart, rows = [];

    function error(text = '') {
        message.textContent = text;
        message.hidden = !text;
    }

    function dirty() {
        return !editor.hidden && caption.value !== (rows[index]?.caption?.replace(/\r\n?/g, '\n') || '');
    }

    function leaveEditor(action) {
        if (afterDiscard || sending) return;
        if (dirty()) {
            afterDiscard = action;
            discard.hidden = false;
            controls();
            find('[data-capture-caption-keep]').focus();
            return;
        }
        editor.hidden = true;
        error();
        controls();
        action();
    }

    function navigate(direction) {
        const next = index + direction;
        if (next < 0 || next >= rows.length || !confirm.hidden || !instance) return;
        leaveEditor(() => instance.goTo(next, true));
    }

    function controls() {
        const photo = rows[index];
        if (!photo) return;
        const primary = photo.isPrimary;
        const editing = !editor.hidden;
        const deleting = !confirm.hidden;
        const blocked = deleting || !!afterDiscard || sending;
        preview.dataset.currentPhotoId = photo.id;
        find('[data-capture-position]').textContent = '第 ' + (index + 1) + ' / ' + rows.length + ' 張';
        find('[data-capture-primary-status]').hidden = !primary;
        find('[data-capture-caption-display]').hidden = editing;
        find('[data-capture-caption-value]').textContent = photo.caption?.trim() ? photo.caption : '尚未填寫圖說';
        actions.hidden = !owner.dataset.galleryChange || deleting;
        find('[data-capture-action="primary"]').disabled = primary || editing || blocked || committed;
        find('[data-capture-action="edit"]').hidden = editing;
        find('[data-capture-action="edit"]').disabled = blocked || committed;
        find('[data-capture-action="delete"]').disabled = blocked || committed;
        for (const control of editor.elements) control.disabled = blocked || committed;
        for (const button of confirm.querySelectorAll('button')) button.disabled = sending || committed;
        viewport.toggleAttribute('data-capture-locked', editing || blocked || rows.length < 2);
        viewport.toggleAttribute('data-capture-editing', editing);
        arrows.forEach((button, direction) => {
            button.hidden = rows.length < 2;
            button.disabled = blocked || (direction === 0 ? index === 0 : index === rows.length - 1);
        });
    }

    function dispose() {
        instance?.dispose();
        instance = null;
    }

    function initialize() {
        if (instance || !rows.length) return;
        const target = viewport.children[index].getBoundingClientRect();
        const frame = viewport.getBoundingClientRect();
        // Position rebuilt slides before KTUI reads the viewport. A pending smooth scroll can
        // otherwise leave the runtime index and the visible image out of sync after a write.
        viewport.scrollTo({ left: viewport.scrollLeft + target.left - frame.left, behavior: 'instant' });
        instance = window.KTCarousel.getOrCreateInstance(carousel);
        controls();
    }

    function load(gallery, selected, fallback = 0, readOnlyPhotos = null) {
        dispose();
        owner = gallery;
        rows = readOnlyPhotos ?? [...gallery.querySelectorAll('[data-gallery-tile]')].map(tile => {
            const trigger = tile.querySelector('[data-gallery-preview]');
            return {
                id: tile.dataset.photoId, caption: tile.dataset.captureCaption, isPrimary: !!tile.querySelector('.gtec-gallery-primary'),
                url: trigger.dataset.galleryPreview, label: trigger.getAttribute('aria-label'), trigger
            };
        });
        const match = selected == null ? -1 : rows.findIndex(row => String(row.id) === selected);
        index = match < 0 ? Math.min(fallback, rows.length - 1) : match;
        if (!rows.length) {
            modal().hide();
            return;
        }
        const slides = rows.map(row => {
            const slide = document.createElement('div');
            slide.dataset.ktCarouselItem = 'true';
            const image = new Image();
            image.src = row.url;
            image.alt = row.label || dialog.getAttribute('aria-label');
            image.draggable = false;
            slide.append(image);
            return slide;
        });
        viewport.replaceChildren(...slides);
        controls();
    }

    document.addEventListener('gtec-capture-open-preview', async event => {
        const trigger = event.target;
        const gallery = trigger.closest('[data-gallery]');
        const title = trigger.closest('[data-photo-preview-title]')?.dataset.photoPreviewTitle;
        if (!title || gallery?.hasAttribute('data-capture-uploading')) return;
        if (owner) {
            if (!editor.hidden && !sending) leaveEditor(() => {
                dialog.addEventListener('hidden', () => {
                    if (trigger.isConnected) trigger.dispatchEvent(new CustomEvent(event.type, { bubbles: true, detail: event.detail }));
                }, { once: true });
                modal().hide();
            });
            return;
        }
        if (loading || dialog.classList.contains('open')) return;
        const url = trigger.closest('[data-photo-preview-url]')?.dataset.photoPreviewUrl;
        let photos = event.detail?.photos;
        if (url || trigger.dataset.photoCollection) {
            loading = true;
            trigger.setAttribute('aria-busy', 'true');
            try {
                if (url) {
                    const response = await fetch(url, { headers: { Accept: 'application/json' } });
                    if (!response.ok || response.redirected) return;
                    photos = await response.json();
                } else photos = JSON.parse(trigger.dataset.photoCollection);
            } catch { return; }
            finally {
                loading = false;
                trigger.removeAttribute('aria-busy');
            }
        }
        if (!trigger.isConnected || (photos ? !photos.length : !gallery?.querySelector('[data-gallery-tile]'))) return;
        opener = trigger;
        const id = trigger.dataset.selectedPhotoId || trigger.closest('[data-query-photo-id]')?.dataset.queryPhotoId
            || trigger.closest('[data-gallery-tile]')?.dataset.photoId;
        const primary = photos ? Math.max(0, photos.findIndex(photo => photo.isPrimary)) : 0;
        dialog.querySelector('.kt-modal-title').textContent = title;
        dialog.setAttribute('aria-label', title);
        simple.hidden = true;
        preview.hidden = false;
        committed = sending = false;
        load(photos ? trigger : gallery, id, primary, photos);
        modal().show();
    });

    dialog.addEventListener('shown', () => { if (owner) initialize(); });
    carousel.addEventListener('kt.carousel.change', event => {
        const next = event.detail.payload.index;
        if (next !== index && (!editor.hidden || !confirm.hidden || sending)) {
            instance.goTo(index);
            return;
        }
        index = next;
        controls();
    });
    carousel.addEventListener('click', event => {
        if (editor.hidden) return;
        const arrow = event.target.closest('[data-kt-carousel-prev], [data-kt-carousel-next]');
        if (!arrow) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        navigate(arrow === arrows[0] ? -1 : 1);
    }, true);
    carousel.addEventListener('keydown', event => {
        if ((editor.hidden && confirm.hidden && !sending) || !['ArrowLeft', 'ArrowRight'].includes(event.key)) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (!editor.hidden) navigate(event.key === 'ArrowLeft' ? -1 : 1);
    }, true);
    // While editing, detect a horizontal gesture without moving the KTUI viewport or blocking vertical scrolling.
    viewport.addEventListener('touchstart', event => {
        touchStart = !editor.hidden && event.touches.length === 1 ? event.changedTouches[0] : null;
    }, { passive: true });
    viewport.addEventListener('touchend', event => {
        if (!touchStart) return;
        const start = touchStart;
        touchStart = null;
        const touch = [...event.changedTouches].find(point => point.identifier === start.identifier);
        if (!touch || editor.hidden) return;
        const dx = touch.clientX - start.clientX;
        const dy = touch.clientY - start.clientY;
        if (Math.abs(dx) > Math.max(Math.abs(dy), viewport.clientWidth / 8)) navigate(dx < 0 ? 1 : -1);
    }, { passive: true });
    viewport.addEventListener('touchcancel', () => { touchStart = null; }, { passive: true });

    async function change(action, value) {
        if (sending || committed || !owner?.dataset.galleryChange) return;
        const photoId = rows[index].id;
        const next = action === 'delete' ? (rows[index + 1] ?? rows[index - 1])?.id : photoId;
        const fallback = index;
        sending = true;
        error();
        controls();
        let operation;
        owner.dispatchEvent(new CustomEvent('gtec-capture-action-request', { bubbles: true, detail: {
            action, photoId, caption: value, complete: task => { operation = task; }
        } }));
        const result = await operation;
        sending = false;
        if (!result?.success || !result.gallery) {
            committed = !!result?.committed;
            error(result?.message || '照片操作處理中，請稍後再試。');
            controls();
            return;
        }
        editor.hidden = confirm.hidden = true;
        load(result.gallery, next, fallback);
        if (rows.length) {
            initialize();
            (action === 'delete' ? carousel : find('[data-capture-action="' + (action === 'caption' ? 'edit' : 'primary') + '"]'))
                .focus({ preventScroll: true });
        }
    }

    preview.addEventListener('click', event => {
        const button = event.target.closest('button');
        if (!button || sending || committed) return;
        if (afterDiscard) {
            const discardConfirmed = button.hasAttribute('data-capture-caption-discard-confirm');
            if (!discardConfirmed && !button.hasAttribute('data-capture-caption-keep')) return;
            const action = afterDiscard;
            afterDiscard = null;
            discard.hidden = true;
            if (discardConfirmed) {
                editor.hidden = true;
                error();
            }
            controls();
            if (discardConfirmed) action();
            else caption.focus();
            return;
        }
        switch (button.dataset.captureAction) {
            case 'primary':
                void change('primary');
                return;
            case 'edit':
                caption.maxLength = Number(owner.dataset.captureCaptionLimit);
                caption.value = rows[index].caption || '';
                editor.hidden = false;
                error();
                controls();
                caption.focus();
                return;
            case 'delete':
                leaveEditor(() => {
                    confirm.hidden = false;
                    controls();
                    find('[data-capture-delete-cancel]').focus();
                });
                return;
        }
        if (button.hasAttribute('data-capture-caption-cancel')) {
            editor.hidden = true;
            error();
            controls();
            find('[data-capture-action="edit"]').focus();
        } else if (button.hasAttribute('data-capture-delete-cancel')) {
            confirm.hidden = true;
            error();
            controls();
            find('[data-capture-action="delete"]').focus();
        } else if (button.hasAttribute('data-capture-delete-confirm')) {
            void change('delete');
        }
    });
    editor.addEventListener('submit', event => {
        event.preventDefault();
        if (!afterDiscard && caption.reportValidity()) void change('caption', caption.value);
    });
    dialog.addEventListener('hide', event => {
        if (!owner || committed) return;
        if (sending || dirty() || afterDiscard) {
            event.detail.payload.cancel = true;
            if (sending) error('照片操作處理中，請稍候。');
            else leaveEditor(() => modal().hide());
        }
    });
    dialog.addEventListener('hidden', () => {
        if (!owner) return;
        const focus = rows[index]?.trigger;
        dispose();
        viewport.replaceChildren();
        delete preview.dataset.currentPhotoId;
        editor.hidden = confirm.hidden = discard.hidden = preview.hidden = true;
        simple.hidden = false;
        error();
        (focus || (opener?.isConnected && opener) || document.querySelector('[data-photo-type].active'))?.focus({ preventScroll: true });
        owner = opener = null;
        afterDiscard = touchStart = null;
        rows = [];
    });
    document.addEventListener('click', event => {
        const link = event.target.closest?.('a[href]');
        if (!owner || committed || (!dirty() && !sending) || !link) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (sending) error('照片操作處理中，請稍候。');
        else leaveEditor(() => link.click());
    }, true);
    window.addEventListener('beforeunload', event => {
        if (owner && !committed && (dirty() || sending)) {
            event.preventDefault();
            event.returnValue = '';
        }
    });
})();
