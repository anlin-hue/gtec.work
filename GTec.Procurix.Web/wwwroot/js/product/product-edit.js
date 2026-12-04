// R06 Desktop editor. Existing KTUI owns modal, scrollspy, dropdown and upload visuals.
(() => {
    'use strict';
    const root = document.getElementById('desktop-product-edit');
    if (!root) return;
    const form = document.getElementById('desktop-master-form');
    const save = root.querySelector('[data-master-save]');
    const toast = (message, error = false) => window.gtecShowToast?.({ type: error ? 'destructive' : 'success', message });
    function masterFormData() {
        const data = new FormData(form);
        for (const field of form.querySelectorAll('[data-decimal-original]'))
            if (field.name && field.value === field.dataset.decimalDisplay) data.set(field.name, field.dataset.decimalOriginal);
        return data;
    }
    const snapshot = () => JSON.stringify([...masterFormData()].filter(([key]) => !['__RequestVerificationToken', 'ExpectedUpdatedAt', 'NamingConfirmation'].includes(key)));
    const initial = snapshot();
    let leaving = false, submitting = false, busy = false;
    const dirty = () => snapshot() !== initial;
    const confirmElement = document.getElementById('master-confirm');
    const confirmation = window.KTModal.getOrCreateInstance(confirmElement);
    const modal = id => window.KTModal.getOrCreateInstance(document.getElementById(id));
    let confirmationQueue = Promise.resolve();
    function ask(message, label = '確認') {
        const run = () => new Promise(resolve => {
            confirmElement.querySelector('[data-confirm-message]').textContent = message;
            const ok = confirmElement.querySelector('[data-confirm-ok]');
            const cancel = confirmElement.querySelector('[data-confirm-cancel]');
            ok.textContent = label;
            ok.disabled = cancel.disabled = true;
            confirmElement.addEventListener('shown', () => { ok.disabled = cancel.disabled = false; }, { once: true });
            let result = false;
            const finish = () => { ok.removeEventListener('click', accept); cancel.removeEventListener('click', reject); resolve(result); };
            const accept = () => { result = true; confirmation.hide(); };
            const reject = () => confirmation.hide();
            ok.addEventListener('click', accept); cancel.addEventListener('click', reject);
            confirmElement.addEventListener('hidden', finish, { once: true });
            confirmation.show();
        });
        const result = confirmationQueue.then(run);
        confirmationQueue = result.then(() => undefined, () => undefined);
        return result;
    }
    window.addEventListener('beforeunload', event => {
        if (dirty() && !leaving && !submitting) { event.preventDefault(); event.returnValue = ''; }
    });
    document.addEventListener('click', async event => {
        const anchor = event.target.closest('a[href]');
        if (!anchor || anchor.target === '_blank' || anchor.hasAttribute('download') || anchor.getAttribute('href')?.startsWith('#')) return;
        const target = new URL(anchor.href, location.href);
        if (target.origin !== location.origin || (target.pathname === location.pathname && target.search === location.search && target.hash)) return;
        if (!dirty() || leaving || submitting) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (await ask('尚有未儲存的變更，確定要離開嗎？')) { leaving = true; location.href = target.href; }
    }, true);
    function validate() {
        let first;
        for (const picker of form.querySelectorAll('[data-edit-picker-validation]')) {
            const key = picker.dataset.editPickerValidation;
            const input = picker.querySelector('input');
            const invalid = input.getAttribute('aria-required') === 'true' && !Number(form.elements.namedItem(key).value);
            setPickerError(picker, invalid ? '請選取' + input.dataset.pickerTitle.slice(2) + '。' : '');
            if (invalid && !first) first = input;
        }
        for (const field of form.querySelectorAll('input,select,textarea')) {
            if (!field.name || field.type === 'hidden' || (originalName && (field.closest('#master-media') || field.readOnly))) continue;
            const invalid = !field.checkValidity();
            field.setAttribute('aria-invalid', String(invalid));
            field.classList.toggle('border-destructive', invalid);
            const message = form.querySelector('[data-valmsg-for="' + CSS.escape(field.name) + '"]');
            if (message && (invalid || message.dataset.clientError)) {
                message.textContent = invalid ? field.validationMessage : '';
                message.classList.toggle('field-validation-error', invalid);
                message.classList.toggle('field-validation-valid', !invalid);
                if (invalid) message.dataset.clientError = '';
                else delete message.dataset.clientError;
            }
            if (invalid && !first) first = field;
        }
        if (first) { toast('資料未儲存，請修正標示欄位。', true); first.scrollIntoView({ block: 'center' }); first.focus(); return false; }
        return true;
    }
    function setPickerError(picker, message) {
        const feedback = picker.nextElementSibling;
        const invalid = Boolean(message);
        picker.classList.toggle('border-destructive', invalid);
        picker.querySelector('input').setAttribute('aria-invalid', String(invalid));
        feedback.textContent = message;
        feedback.classList.toggle('field-validation-error', invalid);
        feedback.classList.toggle('field-validation-valid', !invalid);
    }

    const renameElement = document.getElementById('product-rename-modal');
    const originalName = form.querySelector('[data-original-product-name]');
    let previewing = false;
    let approved = false;
    form.addEventListener('submit', async event => {
        if (submitting || previewing || busy || !validate()) { event.preventDefault(); return; }
        if (root.dataset.sku === 'true' && !approved) {
            event.preventDefault();
            previewing = true;
            save.disabled = true;
            const before = snapshot();
            try {
                const response = await fetch('/Product/Products/SkuRenamePreview/' + form.elements.Id.value,
                    { method: 'POST', body: masterFormData(), headers: { Accept: 'application/json' } });
                const data = await response.json();
                if (!response.ok) throw new Error(data.message || '無法產生品項名稱預覽。');
                if (snapshot() !== before) throw new Error('表單已變更，請重新檢查差異。');
                if (data.changed) {
                    const warning = data.wasOverride ? '目前名稱曾經人工調整，本次規格變更將重新產生 SKU Name。 ' : '';
                    const accepted = await ask(warning + '原名稱：' + (data.oldName ?? '—') +
                        ' ｜新名稱：' + data.newName + ' ｜原因：' + data.reason, '確認儲存');
                    if (!accepted) return;
                }
                if (snapshot() !== before) throw new Error('表單已變更，請重新檢查差異。');
                form.elements.NamingConfirmation.value = data.confirmation || '';
                approved = true;
                previewing = false;
                form.requestSubmit();
            } catch (error) { toast(error.message, true); }
            finally { approved = false; previewing = false; if (!submitting) save.disabled = false; }
            return;
        }
        if (originalName && form.elements.Name.value.trim() !== originalName.value.trim() && !approved) {
            event.preventDefault();
            previewing = true;
            save.disabled = true;
            const before = snapshot();
            try {
                const response = await fetch('/Product/Products/ProductRenamePreview/' + form.elements.Id.value,
                    { method:'POST', body:masterFormData(), headers:{ Accept:'application/json' } });
                const data = await response.json();
                if (!response.ok) throw new Error(data.message || '無法產生品項名稱預覽。');
                if (snapshot() !== before) throw new Error('表單已變更，請重新檢查差異。');
                const rows = data.rows;
                if (rows.length) {
                    const changed = rows.filter(row => row.oldName !== row.newName).length;
                    renameElement.querySelector('[data-product-rename-summary]').textContent =
                        data.productCode + ' · ' + data.oldName + ' → ' + data.newName +
                        '｜品項 ' + rows.length + ' 筆｜變更 ' + changed + ' 筆｜人工覆寫推定 ' + rows.filter(row => row.wasOverride).length + ' 筆';
                    renameElement.querySelector('[data-product-rename-rows]').replaceChildren(...rows.map(row => {
                        const item = document.createElement('li');
                        item.className = 'py-3 break-words';
                        item.textContent = row.code + '｜' + (row.oldName ?? '—') + ' → ' + row.newName;
                        return item;
                    }));
                    const dialog = modal('product-rename-modal');
                    const button = renameElement.querySelector('[data-product-rename-confirm]');
                    const accepted = await new Promise(resolve => {
                        let confirmed = false;
                        const accept = () => { confirmed = true; dialog.hide(); };
                        button.addEventListener('click', accept);
                        renameElement.addEventListener('hidden', () => {
                            button.removeEventListener('click', accept);
                            resolve(confirmed);
                        }, { once:true });
                        dialog.show();
                    });
                    if (!accepted) return;
                }
                if (snapshot() !== before) throw new Error('表單已變更，請重新檢查差異。');
                form.elements.NamingConfirmation.value = data.confirmation || '';
                approved = true;
                previewing = false;
                form.requestSubmit();
            } catch (error) { toast(error.message, true); }
            finally { approved = false; previewing = false; if (!submitting) save.disabled = false; }
            return;
        }
        // Display formatting must not round an unchanged persisted decimal on ordinary Save.
        for (const field of form.querySelectorAll('[data-decimal-original]'))
            if (field.value === field.dataset.decimalDisplay) field.value = field.dataset.decimalOriginal;
        submitting = true; save.disabled = true; save.setAttribute('aria-busy', 'true'); save.textContent = '儲存中…';
    });
    let namingTimer, namingGeneration = 0;
    form.addEventListener('input', scheduleNaming);
    form.addEventListener('change', scheduleNaming);
    function scheduleNaming() {
        if (root.dataset.sku !== 'true') return;
        clearTimeout(namingTimer);
        namingTimer = setTimeout(async () => {
            const generation = ++namingGeneration;
            const id = form.elements.namedItem('Id').value;
            try {
                const response = await fetch('/Product/Products/DesktopNamePreview/' + id + '?sku=true', { method: 'POST', body: masterFormData(), credentials: 'same-origin' });
                if (!response.ok || response.redirected) return;
                const data = await response.json(); if (generation !== namingGeneration) return;
                root.querySelector('[data-suggested-name]').textContent = data.name + (data.duplicate ? '（已有同名 SKU）' : '');
                root.querySelector('[data-apply-suggested]').dataset.name = data.name;
            } catch { /* Existing explicit save validation remains authoritative. */ }
        }, 300);
    }
    if (originalName) {
        const anchors = [...root.querySelectorAll('[data-kt-scrollspy-anchor]')];
        const sections = anchors.map(anchor => document.querySelector(anchor.hash));
        const syncOffsets = () => {
            const inset = parseFloat(getComputedStyle(sections[0]).scrollMarginTop);
            const scroll = document.scrollingElement;
            const max = scroll.scrollHeight - scroll.clientHeight;
            const start = Math.min(max, Math.max(0, sections[0].offsetTop - inset));
            const range = sections.at(-1).offsetTop - inset - start;
            const ratio = range > 0 ? Math.min(1, (max - start) / range) : 1;
            sections.forEach((section, i) => {
                const destination = Math.floor(start + Math.max(0, section.offsetTop - inset - start) * ratio);
                anchors[i].dataset.ktScrollspyAnchorOffset = section.offsetTop - destination;
            });
        };
        new ResizeObserver(syncOffsets).observe(form);
        window.addEventListener('resize', syncOffsets);
        syncOffsets();
    }
    const serverMessage = form.querySelector('.field-validation-error[data-valmsg-for]');
    const serverPicker = serverMessage && form.querySelector('[data-edit-picker-validation="' + CSS.escape(serverMessage.dataset.valmsgFor) + '"]');
    if (serverPicker) setPickerError(serverPicker, serverMessage.textContent);
    const serverInvalid = serverPicker || form.querySelector('.input-validation-error') || (serverMessage ? form.querySelector('[name="' + CSS.escape(serverMessage.dataset.valmsgFor) + '"]') : null);
    if (serverInvalid) { serverInvalid.setAttribute('aria-invalid', 'true'); serverInvalid.classList.add('border-destructive'); serverInvalid.scrollIntoView({ block: 'center' }); toast('資料未儲存，請修正標示欄位。', true); }
    async function refreshImmediate(mediaOnly) {
        const response = await fetch(location.href, { credentials: 'same-origin', cache: 'no-store' });
        if (!response.ok || response.redirected) throw new Error('操作完成，但頁面資料無法更新；請重新載入。');
        const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
        for (const id of (mediaOnly ? ['master-media'] : root.dataset.sku === 'true' ? ['master-title-status', 'master-photos', 'master-vendors', 'master-skus', 'master-sku-state'] : ['master-skus', 'master-product-status', 'master-media'])) {
            const current = document.getElementById(id), next = doc.getElementById(id);
            if (current && next) {
                current.querySelectorAll('[data-switch-tooltip]').forEach(trigger => window.KTTooltip?.getInstance(trigger)?.hide());
                current.replaceWith(next);
            }
        }
        if (root.dataset.sku !== 'true') { window.KTMenu?.createInstances(); window.gtecInitProductMedia?.(); }
        window.KTTooltip?.createInstances();
        const stamp = doc.querySelector('[name="ExpectedUpdatedAt"]');
        if (stamp && !mediaOnly && (root.dataset.sku === 'true' || !dirty()))
            form.elements.namedItem('ExpectedUpdatedAt').value = stamp.value;
        // No form baseline reset: immediate actions never discard unsaved master fields.
    }
    async function mutate(url, data, button, successMessage, mediaOnly = false, reportError = message => toast(message, true)) {
        if (busy) return false;
        busy = true; if (button) button.disabled = true;
        data.set('__RequestVerificationToken', form.elements.namedItem('__RequestVerificationToken').value);
        try {
            const response = await fetch(url, { method: 'POST', body: data, credentials: 'same-origin', headers: { Accept: 'application/json' } });
            const result = await response.json().catch(() => ({}));
            if (!response.ok || response.redirected) throw new Error(result.message || (response.status === 403 ? '無權限執行此操作。' : '操作失敗，請重新載入後再試。'));
            await refreshImmediate(mediaOnly); toast(successMessage || result.message || '操作已完成'); return true;
        } catch (error) { reportError(error.message); return false; }
        finally { busy = false; if (button) button.disabled = false; syncPhotoUploadControls(); }
    }
    if (root.dataset.sku !== 'true') {
        root.addEventListener('change', async event => {
            const control = event.target.closest('[data-product-status-switch]');
            if (!control) return;
            const previous = control.dataset.currentActive === 'true';
            const requested = control.checked;
            control.checked = previous;
            if (busy || !await ask('確定要執行「' + (requested ? '啟用' : '停用') + '」？此操作立即生效。')) return;
            const data = new FormData(); data.set('active', String(requested));
            // No name on the switch: it is excluded from the ordinary form snapshot/save.
            await mutate(control.dataset.statusUrl, data, control);
        });
    }
    root.addEventListener('change', event => {
        const picker = form.querySelector('[data-edit-picker-validation="' + CSS.escape(event.target.id) + '"]');
        if (picker && (event.target.value || event.target.id === 'BrandId')) setPickerError(picker, '');
        if (event.target.id === 'EditAttributeId') { addAttribute(); event.target.value = ''; }
    });
    // Keyboard focus uses the same native KTUI tooltip instance as hover.
    root.addEventListener('focusin', event => {
        const trigger = event.target.closest('[data-switch-tooltip]');
        if (trigger) window.KTTooltip?.getOrCreateInstance(trigger)?.show();
    });
    root.addEventListener('focusout', event => {
        const trigger = event.target.closest('[data-switch-tooltip]');
        if (trigger && !trigger.contains(event.relatedTarget)) window.KTTooltip?.getOrCreateInstance(trigger)?.hide();
    });
    if (root.dataset.sku === 'true') {
        root.addEventListener('change', async event => {
            const control = event.target.closest('[data-sku-switch]');
            if (!control) return;
            const previous = control.dataset.currentActive === 'true';
            const requested = control.checked;
            control.checked = previous;
            // Default is an explicit set action; an existing default can never be cleared here.
            if (busy || control.dataset.skuSwitch === 'default' && (previous || !requested)) return;
            const label = control.dataset.skuSwitch === 'default' ? '設為預設 SKU' : requested ? '啟用' : '停用';
            if (!await ask('確定要執行「' + label + '」？此操作立即生效。')) return;
            const data = new FormData();
            if (control.dataset.skuSwitch === 'status') data.set('active', String(requested));
            await mutate(control.dataset.statusUrl, data, control);
        });
    }
    root.addEventListener('click', async event => {
        const mediaButton = event.target.closest('button[data-media-url], [data-media-submit]');
        if (mediaButton) {
            const data = new FormData();
            const upload = mediaButton.closest('[data-product-media-form]');
            if (upload) {
                const files = upload.querySelector('[data-media-files]').files;
                if (!files.length) { toast('請至少選擇一個照片或影片檔案。', true); return; }
                for (const file of files) data.append('files', file);
                data.set('title', upload.querySelector('[data-media-title]').value);
            }
            if (mediaButton.dataset.mediaDirection) data.set('direction', mediaButton.dataset.mediaDirection);
            if (mediaButton.hasAttribute('data-media-delete') && !await ask('確定刪除此媒體？')) return;
            await mutate(upload?.dataset.mediaUrl || mediaButton.dataset.mediaUrl, data, mediaButton, null, true);
            return;
        }
        const action = event.target.closest('[data-immediate-url]');
        if (action) {
            if (!await ask('確定要執行「' + action.textContent.trim() + '」？此操作立即生效。')) return;
            const data = new FormData();
            if (action.dataset.active != null) data.set('active', action.dataset.active);
            if (action.dataset.photoAction) { data.set('action', action.dataset.photoAction); data.set('photoId', action.dataset.photoId); }
            await mutate(action.dataset.immediateUrl, data, action); return;
        }
        if (event.target.closest('[data-apply-suggested]')) { form.elements.namedItem('Name').value = event.target.closest('[data-apply-suggested]').dataset.name || root.querySelector('[data-suggested-name]').textContent; return; }
        const remove = event.target.closest('[data-remove-attribute]');
        if (remove && await ask('確定移除此屬性關聯？不會刪除屬性主檔。')) { remove.closest('[data-attribute-row]').remove(); reindex(); scheduleNaming(); }
        const upload = event.target.closest('[data-upload-photos]');
        if (upload) {
            const input = root.querySelector('#master-photos [data-photo-files]');
            if (!input?.files.length || !validatePhotos(input.files)) { syncPhotoUploadControls(); return; }
            const data = new FormData(); for (const file of input.files) data.append('files', file);
            await mutate('/Product/Products/SkuPhotoUpload/' + upload.closest('[data-sku-upload]').dataset.skuUpload, data, upload);
        }
    });
    const attributeEditor = window.gtecProductAttributes(root.querySelector('[data-attribute-editor]'));
    function reindex() { attributeEditor.reindex(); }
    function addAttribute() {
        if (attributeEditor.add(attributeEditor.picker.value)) scheduleNaming();
        else if (attributeEditor.picker.value) toast('不可重複加入同一屬性。', true);
    }
    window.gtecInitSkuVendorDrawer?.({ root, form, mutate, toast });
    function photoLimits() {
        const photoRoot = root.querySelector('#master-photos');
        if (!photoRoot) return null;
        const current = Number(photoRoot.dataset.photoActiveCount), maxCount = Number(photoRoot.dataset.photoMaxCount), maxBytes = Number(photoRoot.dataset.photoMaxBytes);
        if (!Number.isInteger(current) || current < 0 || !Number.isInteger(maxCount) || maxCount <= 0 || !Number.isInteger(maxBytes) || maxBytes <= 0) return null;
        return { current, maxCount, maxBytes };
    }
    function photoUploadError(current, maxCount, maxBytes, files) {
        // All-or-nothing batch: count, then every type, then every size.
        const batch = [...files];
        if (current + batch.length > maxCount)
            return current >= maxCount ? `照片已達上限，每個品項最多 ${maxCount} 張有效照片。` : `目前已有 ${current} 張照片，最多只能再上傳 ${Math.max(0, maxCount - current)} 張。`;
        for (const file of batch)
            if (!/\.(jpg|jpeg|png|webp)$/i.test(file.name) || !['image/jpeg', 'image/png', 'image/webp'].includes((file.type || '').toLowerCase()))
                return `「${file.name}」格式不支援，僅接受 JPG / JPEG / PNG / WEBP。`;
        for (const file of batch) {
            if (file.size <= 0) return `「${file.name}」檔案為空，請選擇有效照片。`;
            if (file.size > maxBytes) return `「${file.name}」超過 10 MB，請選擇較小的照片。`;
        }
        return '';
    }
    function validatePhotos(files, notify = true) {
        const limits = photoLimits();
        const error = limits ? photoUploadError(limits.current, limits.maxCount, limits.maxBytes, files) : '無法取得照片數量，請重新載入後再試。';
        if (error && notify) toast(error, true);
        return !error;
    }
    function syncPhotoUploadControls() {
        const limits = photoLimits(), photoRoot = root.querySelector('#master-photos');
        if (!photoRoot) return;
        const input = photoRoot.querySelector('[data-photo-files]'), browse = photoRoot.querySelector('[data-photo-browse]'), upload = photoRoot.querySelector('[data-upload-photos]');
        const full = !limits || limits.current >= limits.maxCount;
        if (browse) browse.disabled = busy || full;
        if (upload) upload.disabled = busy || full || !input?.files.length || !validatePhotos(input.files, false);
        photoRoot.querySelector('[data-photo-dropzone]')?.setAttribute('aria-disabled', String(busy || full));
    }
    function clearPhotoPending() {
        const input = root.querySelector('#master-photos [data-photo-files]'); if (input) input.value = '';
        const pending = root.querySelector('#master-photos [data-photo-pending]');
        pending?.querySelectorAll('[data-object-url]').forEach(image => URL.revokeObjectURL(image.dataset.objectUrl));
        pending?.replaceChildren(); syncPhotoUploadControls();
    }
    root.addEventListener('change', event => {
        if (!event.target.matches('[data-photo-files]')) return;
        if (!validatePhotos(event.target.files)) { clearPhotoPending(); return; }
        const list = root.querySelector('#master-photos [data-photo-pending]');
        list.querySelectorAll('[data-object-url]').forEach(image => URL.revokeObjectURL(image.dataset.objectUrl)); list.replaceChildren();
        for (const file of event.target.files) {
            const card = document.createElement('div'); card.className = 'w-40';
            const preview = document.createElement('div'); preview.className = 'gtec-photo-preview aspect-square w-full bg-muted rounded-lg overflow-hidden';
            const image = document.createElement('img'); image.className = 'w-full h-full object-contain object-center'; image.alt = file.name;
            const url = URL.createObjectURL(file); image.dataset.objectUrl = url;
            image.onload = () => { URL.revokeObjectURL(url); delete image.dataset.objectUrl; }; image.src = url; preview.append(image); card.append(preview); list.append(card);
        }
        syncPhotoUploadControls();
    });
    function choosePhotoFiles() {
        const input = root.querySelector('#master-photos [data-photo-files]'), limits = photoLimits();
        if (!input || busy) return;
        if (!limits) { toast('無法取得照片數量，請重新載入後再試。', true); return; }
        if (limits.current >= limits.maxCount) { toast(`照片已達上限，每個品項最多 ${limits.maxCount} 張有效照片。`, true); return; }
        input.click();
    }
    root.addEventListener('click', event => { if (event.target.closest('[data-photo-dropzone]')) { event.preventDefault(); choosePhotoFiles(); } });
    root.addEventListener('keydown', event => { if (event.target.matches('[data-photo-dropzone]') && ['Enter', ' '].includes(event.key)) { event.preventDefault(); choosePhotoFiles(); } });
    syncPhotoUploadControls();
    let dragged, photoOriginalNodes = [], photoSortSaving = false;
    const photoOrder = list => [...list.querySelectorAll(':scope > [data-photo-id]')].map(photo => photo.dataset.photoId);
    root.addEventListener('dragstart', event => {
        const card = event.target.closest('[data-photo-list] > [data-photo-id]');
        if (!card) return;
        const list = card.parentElement;
        if (busy || photoSortSaving || !card.draggable || !list.dataset.photoSortUrl || list.dataset.sortUncertain === 'true') {
            event.preventDefault(); return;
        }
        dragged = card; photoOriginalNodes = [...list.children];
    });
    root.addEventListener('dragover', event => { if (event.target.closest('[data-photo-dropzone],[data-photo-list]')) event.preventDefault(); });
    root.addEventListener('drop', event => {
        const zone = event.target.closest('[data-photo-dropzone]');
        if (zone && event.dataTransfer.files.length) {
            event.preventDefault();
            const input = root.querySelector('#master-photos [data-photo-files]');
            if (!input) return;
            if (!validatePhotos(event.dataTransfer.files)) { clearPhotoPending(); return; }
            input.files = event.dataTransfer.files; input.dispatchEvent(new Event('change', { bubbles: true }));
        }
        const target = event.target.closest('[data-photo-list] > [data-photo-id]');
        if (dragged && target && dragged !== target && dragged.parentElement === target.parentElement) {
            event.preventDefault();
            if (photoOriginalNodes.indexOf(dragged) < photoOriginalNodes.indexOf(target)) target.after(dragged);
            else target.before(dragged);
        }
    });
    root.addEventListener('dragend', async () => {
        if (!dragged) return;
        const list = dragged.parentElement, originalNodes = photoOriginalNodes;
        dragged = null; photoOriginalNodes = [];
        await persistPhotoOrder(list, originalNodes);
    });

    async function persistPhotoOrder(list, originalNodes) {
        const originalOrder = originalNodes.map(photo => photo.dataset.photoId);
        if (JSON.stringify(photoOrder(list)) === JSON.stringify(originalOrder)) return;
        const restoreLocalOrder = () => originalNodes.forEach(photo => { if (photo.parentElement === list) list.appendChild(photo); });
        if (busy || photoSortSaving) { restoreLocalOrder(); toast('作業進行中，請稍後再調整照片順序。', true); return; }
        photoSortSaving = true;
        try {
            const data = new FormData(); data.set('action', 'Sort');
            photoOrder(list).forEach(id => data.append('order', id));
            if (!await mutate(list.dataset.photoSortUrl, data, null, '照片順序已更新')) {
                // Recover server order without reloading or resetting dirty master inputs.
                busy = true;
                try { await refreshImmediate(); }
                catch {
                    restoreLocalOrder(); list.dataset.sortUncertain = 'true';
                    list.querySelectorAll(':scope > [data-photo-id]').forEach(photo => photo.draggable = false);
                    toast('無法取得目前照片順序；請重新載入後再試。', true);
                } finally { busy = false; }
            }
        } finally { photoSortSaving = false; }
    }

    let touchSort, touchDraggedCard;
    root.addEventListener('pointerdown', event => {
        touchDraggedCard = null;
        const handle = event.target.closest('[data-gallery-card-sort="true"]');
        if (event.target.closest('[data-gallery-action]')) return;
        if (!handle || event.pointerType === 'mouse' || busy || photoSortSaving || touchSort) return;
        const card = handle.closest('[data-photo-list] > [data-photo-id]');
        const list = card.parentElement;
        if (!card.draggable || !list.dataset.photoSortUrl || list.dataset.sortUncertain === 'true') return;
        event.target.setPointerCapture(event.pointerId);
        card.dataset.photoSorting = '';
        touchSort = { pointerId: event.pointerId, card, list, original: [...list.children], target: null };
    });
    root.addEventListener('pointermove', event => {
        if (touchSort?.pointerId !== event.pointerId) return;
        const target = document.elementFromPoint(event.clientX, event.clientY)?.closest('[data-photo-list] > [data-photo-id]');
        touchSort.target = target?.parentElement === touchSort.list ? target : null;
    });
    function endTouchSort(event) {
        if (touchSort?.pointerId !== event.pointerId) return;
        const { card, list, original, target } = touchSort;
        touchSort = null;
        delete card.dataset.photoSorting;
        if (event.type !== 'pointerup' || !target || target === card) return;
        touchDraggedCard = card;
        if (original.indexOf(card) < original.indexOf(target)) target.after(card);
        else target.before(card);
        void persistPhotoOrder(list, original);
    }
    root.addEventListener('pointerup', endTouchSort);
    root.addEventListener('pointercancel', endTouchSort);
    root.addEventListener('lostpointercapture', endTouchSort);
    root.addEventListener('click', event => {
        if (event.detail !== 0 && touchDraggedCard && touchDraggedCard.contains(event.target))
            event.stopPropagation();
    });
    root.addEventListener('keydown', event => {
        const handle = event.target.closest('[data-gallery-card-sort="true"] > [data-gallery-preview]');
        if (!handle || busy || photoSortSaving || !['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) return;
        const card = handle.closest('[data-photo-list] > [data-photo-id]');
        const list = card.parentElement;
        if (!list.dataset.photoSortUrl || list.dataset.sortUncertain === 'true') return;
        const backwards = ['ArrowLeft', 'ArrowUp'].includes(event.key);
        const target = backwards ? card.previousElementSibling : card.nextElementSibling;
        if (!target) return;
        event.preventDefault();
        const original = [...list.children];
        if (backwards) target.before(card);
        else target.after(card);
        handle.focus({ preventScroll: true });
        void persistPhotoOrder(list, original);
    });

    window.gtecInitSkuTransferDrawer?.({
        root, mutate,
        async canOpen() {
            if (!dirty()) return true;
            if (await ask('移轉前請先儲存，或捨棄未儲存的變更後繼續。', '捨棄並繼續')) {
                leaving = true;
                location.hash = 'sku-transfer';
                location.reload();
            }
            return false;
        },
        finish() {
            leaving = true;
            location.href = form.elements.namedItem('ReturnUrl').value;
        }
    });
})();
