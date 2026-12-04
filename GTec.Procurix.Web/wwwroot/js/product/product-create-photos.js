(() => {
    'use strict';
    const root = document.querySelector('[data-create-photos]');
    if (!root) return;
    const files = root.querySelector('[data-create-photo-files]');
    const primaryIndex = root.querySelector('[data-create-photo-primary]');
    const picker = document.createElement('input');
    picker.type = 'file';
    picker.multiple = true;
    picker.accept = '.jpg,.jpeg,.png,.webp';
    const zone = root.querySelector('[data-create-dropzone]');
    const browse = root.querySelector('[data-create-photo-browse]');
    const list = root.querySelector('[data-create-photo-list]');
    const count = root.querySelector('[data-create-photo-count]');
    const error = root.querySelector('[data-create-photo-error]');
    const skuGallery = Boolean(root.closest('[data-sku-create]'));
    const pending = [];
    let primary;
    let checking = false;
    let drag;

    const action = (label, icon, name) => {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'kt-btn kt-btn-icon kt-btn-xs kt-btn-outline';
        button.setAttribute('aria-label', label);
        button.title = label;
        button.setAttribute('data-create-photo-' + name, '');
        const symbol = document.createElement('i');
        symbol.className = icon;
        symbol.setAttribute('aria-hidden', 'true');
        button.append(symbol);
        return button;
    };

    function sync() {
        const payload = new DataTransfer();
        for (const item of pending) payload.items.add(item.file);
        files.files = payload.files;
        primaryIndex.value = primary ? String(pending.indexOf(primary)) : '';
        count.textContent = '待上傳 ' + pending.length + '／5 張';
        root.dataset.pendingCount = String(pending.length);
    }

    function render(focus) {
        list.replaceChildren();
        pending.forEach((item, index) => {
            const tile = document.createElement('li');
            tile.className = 'create-photo-tile grid gap-1';
            tile.dataset.photoIndex = String(index);
            const thumb = document.createElement(skuGallery ? 'button' : 'div');
            if (skuGallery) {
                thumb.type = 'button';
                thumb.dataset.previewPhoto = item.url;
                thumb.setAttribute('aria-label', '預覽照片：' + item.file.name);
            }
            thumb.className = 'create-photo-thumb rounded-lg border border-border bg-muted';
            const img = new Image();
            img.src = item.url;
            img.alt = item.file.name;
            thumb.append(img);
            if (item === primary) {
                const star = document.createElement('span');
                star.className = 'create-photo-star rounded';
                star.setAttribute('role', 'img');
                star.setAttribute('aria-label', '主圖');
                const icon = document.createElement('i');
                icon.className = 'ki-solid ki-star';
                icon.setAttribute('aria-hidden', 'true');
                star.append(icon);
                thumb.append(star);
            }
            const controls = document.createElement('div');
            controls.className = 'flex justify-center gap-1';
            const handle = action('拖曳排序，或使用方向鍵', 'ki-filled ki-dots-vertical', 'drag');
            controls.append(handle);
            if (item !== primary) controls.append(action('設為主圖', 'ki-outline ki-star', 'set-primary'));
            controls.append(action('移除照片', 'ki-filled ki-trash', 'remove'));
            tile.append(thumb, controls);
            list.append(tile);
            if (item === focus) handle.focus({ preventScroll: true });
        });
        sync();
    }

    async function add(incoming) {
        if (!incoming.length || checking) return;
        error.textContent = '';
        if (pending.length + incoming.length > 5) {
            error.textContent = '最多可加入五張照片，本批未加入。';
            return;
        }
        checking = true;
        root.dataset.photoChecking = 'true';
        const batch = [];
        try {
            for (const file of incoming) {
                const extension = file.name.split('.').pop().toLowerCase();
                if (!['jpg', 'jpeg', 'png', 'webp'].includes(extension) || !file.size || file.size > 10 * 1024 * 1024) throw new Error();
                const bytes = new Uint8Array(await file.slice(0, 12).arrayBuffer());
                const ascii = (start, end) => String.fromCharCode(...bytes.slice(start, end));
                const valid = extension === 'png' ? [137,80,78,71,13,10,26,10].every((b,i) => bytes[i] === b)
                    : extension === 'webp' ? ascii(0,4) === 'RIFF' && ascii(8,12) === 'WEBP'
                    : bytes[0] === 255 && bytes[1] === 216 && bytes[2] === 255;
                if (!valid) throw new Error();
                const url = URL.createObjectURL(file);
                batch.push({ file, url });
                const image = new Image();
                image.src = url;
                await image.decode();
            }
            pending.push(...batch);
            primary ??= pending[0];
            render();
        } catch {
            for (const item of batch) URL.revokeObjectURL(item.url);
            error.textContent = '請選擇有效的 JPG、PNG 或 WebP 照片，每張最多 10 MB。本批未加入。';
        } finally {
            checking = false;
            delete root.dataset.photoChecking;
        }
    }

    browse.addEventListener('click', () => picker.click());
    zone.addEventListener('click', event => { if (!event.target.closest('button')) picker.click(); });
    picker.addEventListener('change', () => {
        void add([...picker.files]);
        picker.value = '';
    });
    zone.addEventListener('dragover', event => {
        event.preventDefault();
        zone.dataset.dragOver = '';
    });
    zone.addEventListener('dragleave', event => {
        if (!zone.contains(event.relatedTarget)) delete zone.dataset.dragOver;
    });
    zone.addEventListener('drop', event => {
        event.preventDefault();
        delete zone.dataset.dragOver;
        void add([...event.dataTransfer.files]);
    });

    list.addEventListener('click', event => {
        const tile = event.target.closest('[data-photo-index]');
        if (!tile || checking) return;
        const index = Number(tile.dataset.photoIndex);
        const item = pending[index];
        if (event.target.closest('[data-create-photo-set-primary]')) primary = item;
        else if (event.target.closest('[data-create-photo-remove]')) {
            pending.splice(index, 1);
            URL.revokeObjectURL(item.url);
            if (primary === item) primary = pending[0];
        } else return;
        render();
    });

    function reorder(from, to) {
        if (from === to || to < 0 || to >= pending.length) return;
        const [item] = pending.splice(from, 1);
        pending.splice(to, 0, item);
        render(item);
    }

    list.addEventListener('pointerdown', event => {
        const handle = event.target.closest('[data-create-photo-drag]');
        if (!handle || event.button !== 0 || checking) return;
        const tile = handle.closest('[data-photo-index]');
        handle.setPointerCapture(event.pointerId);
        tile.dataset.createPhotoDragging = '';
        drag = { tile, pointer: event.pointerId };
    });
    list.addEventListener('pointerup', event => {
        if (drag?.pointer !== event.pointerId) return;
        const target = document.elementFromPoint(event.clientX, event.clientY)?.closest('[data-photo-index]');
        const source = drag.tile;
        delete source.dataset.createPhotoDragging;
        drag = null;
        if (target && list.contains(target)) reorder(Number(source.dataset.photoIndex), Number(target.dataset.photoIndex));
    });
    list.addEventListener('lostpointercapture', event => {
        if (drag?.pointer !== event.pointerId) return;
        delete drag.tile.dataset.createPhotoDragging;
        drag = null;
    });
    list.addEventListener('keydown', event => {
        if (!event.target.matches('[data-create-photo-drag]') || checking) return;
        const delta = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[event.key];
        if (!delta) return;
        event.preventDefault();
        const from = Number(event.target.closest('[data-photo-index]').dataset.photoIndex);
        reorder(from, from + delta);
    });
})();
