(() => {
    'use strict';

    const page = document.getElementById('single-receive');
    if (!page || page.dataset.initialized) return;
    page.dataset.initialized = 'true';
    const form = document.getElementById('single-receive-form');
    const dialog = document.getElementById('receive-confirm');
    const picker = document.getElementById('asset_master_picker_drawer');
    const skuId = document.getElementById('ReceiveSkuId');
    const reviewButton = form.querySelector('[data-receive-review]');
    const confirmButton = dialog.querySelector('[data-receive-confirm-ok]');
    const cancelButton = dialog.querySelector('[data-receive-confirm-cancel]');
    const modal = () => window.KTModal.getOrCreateInstance(dialog);
    const toast = (message, type = 'destructive') => window.gtecShowToast?.({ type, message });
    const validationToast = () => toast('資料未儲存，請修正標示欄位。');
    const read = (scope, name) => scope.elements.namedItem(name)?.value ?? '';
    const number = value => Number(value) || null;
    const value = (scope, name) => read(scope, name).trim() || null;
    const rootUrl = page.dataset.baseUrl.replace(/\/Index\/?$/i, '');
    const token = read(form, '__RequestVerificationToken');

    const sectionLinks = [...page.querySelectorAll('#receive-page-sidebar [data-kt-scrollspy-anchor]')];
    const sections = sectionLinks.map(link => document.querySelector(link.hash));
    function syncScrollSpyOffsets() {
        // KTUI uses the same anchor offset for navigation and activation. Distribute the
        // destinations across the reachable scroll range when the document ends early.
        const inset = parseFloat(getComputedStyle(sections[0]).scrollMarginTop);
        const root = document.scrollingElement;
        const maxScroll = root.scrollHeight - root.clientHeight;
        const first = Math.max(0, sections[0].offsetTop - inset);
        const last = sections.at(-1).offsetTop - inset;
        const start = Math.min(first, maxScroll);
        const ratio = last > start ? Math.min(1, (maxScroll - start) / (last - start)) : 1;
        sections.forEach((section, index) => {
            const destination = Math.floor(start + Math.max(0, section.offsetTop - inset - start) * ratio);
            sectionLinks[index].dataset.ktScrollspyAnchorOffset = section.offsetTop - destination;
        });
    }
    new ResizeObserver(syncScrollSpyOffsets).observe(form);
    window.addEventListener('resize', syncScrollSpyOffsets);
    syncScrollSpyOffsets();

    const requests = new Map();
    let selected = null, posting = false, leaving = false, pendingConfirmation = null;
    document.addEventListener('show', event => {
        if (!event.target.matches?.('[data-kt-drawer], [data-kt-modal]') || document.body.style.overflow === 'hidden') return;
        const width = Math.max(0, window.innerWidth - document.documentElement.clientWidth);
        document.body.style.setProperty('--receive-page-scrollbar', width + 'px');
    }, true);

    const pageSnapshot = () => JSON.stringify([...new FormData(form)].filter(([key]) => key !== '__RequestVerificationToken'));
    const originalPage = pageSnapshot();
    const dirty = () => pageSnapshot() !== originalPage || selected !== null;

    async function api(action, { query, body, signal } = {}) {
        const suffix = query ? '?' + new URLSearchParams(query) : '';
        const response = await fetch(rootUrl + '/' + action + suffix, {
            method: body === undefined ? 'GET' : 'POST',
            headers: body === undefined ? { Accept: 'application/json' }
                : { Accept: 'application/json', 'Content-Type': 'application/json', RequestVerificationToken: token },
            body: body === undefined ? undefined : JSON.stringify(body),
            signal
        });
        const result = await response.json().catch(() => null);
        if (!response.ok || !result) throw Object.assign(new Error(result?.message ?? '無法讀取資料，請稍後再試。'), { result });
        return result;
    }

    async function latest(channel, action, options = {}) {
        requests.get(channel)?.abort();
        const controller = new AbortController();
        requests.set(channel, controller);
        try {
            const result = await api(action, { ...options, signal: controller.signal });
            return requests.get(channel) === controller ? result : undefined;
        } catch (error) {
            if (error.name !== 'AbortError' && requests.get(channel) === controller) throw error;
        } finally {
            if (requests.get(channel) === controller) requests.delete(channel);
        }
    }

    function setError(scope, key, message) {
        const row = key.startsWith('Attribute:') ? scope.querySelector('[data-attribute-id="' + CSS.escape(key.slice(10)) + '"]') : null;
        const field = row?.querySelector('input:not([type=hidden]),select') ??
            scope.elements?.namedItem(key) ?? scope.querySelector('[name="' + CSS.escape(key) + '"]');
        const target = field?.type === 'hidden' ? document.getElementById(field.id + '_PickerText') ?? field : field;
        if (target instanceof HTMLElement) {
            target.setAttribute('aria-invalid', String(Boolean(message)));
            (target.closest('.kt-input') ?? target).classList.toggle('border-destructive', Boolean(message));
        }
        const feedback = row?.querySelector('[data-attribute-message]') ?? scope.querySelector('[data-valmsg-for="' + CSS.escape(key) + '"]');
        if (feedback) feedback.textContent = message || '';
        if (message && !feedback) toast(message);
        return target;
    }

    function clearFieldError(event) {
        const field = event.target;
        if (!field.name) return;
        const row = field.closest('[data-attribute-row]');
        const scope = field.form ?? field.closest('[data-receive-existing-product]');
        if (scope) setError(scope, row ? 'Attribute:' + row.dataset.attributeId : field.name, '');
    }

    function validate(scope) {
        let first = null;
        for (const field of scope.querySelectorAll('input[name],select[name],textarea[name]')) {
            if (field.disabled || field.type === 'hidden' || field.readOnly) continue;
            let error = field.checkValidity() ? '' : field.validationMessage;
            const raw = field.value.trim();
            if (field.required && !raw) error = '請填寫此欄位。';
            if (raw && field.inputMode === 'decimal') {
                const quantity = field.name === 'Quantity';
                const amount = quantity || field.name === 'UnitCost';
                const pattern = amount ? /^\d{1,14}(?:\.\d{1,4})?$/ : /^-?\d+(?:\.\d+)?$/;
                if (!pattern.test(raw) || quantity && Number(raw) <= 0) error = '請輸入有效數值。';
            }
            const row = field.closest('[data-attribute-row]');
            const target = setError(scope, row ? 'Attribute:' + row.dataset.attributeId : field.name, error);
            if (error && !first) first = target;
        }
        if (first) {
            validationToast();
            first.focus();
        }
        return !first;
    }

    function summary(element, fields) {
        element.replaceChildren();
        for (const [name, detail] of fields) {
            const row = document.createElement('div');
            const label = document.createElement('dt');
            label.className = 'font-medium text-secondary-foreground';
            label.textContent = name;
            const text = document.createElement('dd');
            text.textContent = detail || '—';
            row.append(label, text);
            element.append(row);
        }
        element.classList.toggle('hidden', !fields.length);
    }

    function renderSelection() {
        const fields = selected ? [
            ['物料名稱', selected.productName], ['物料代碼', selected.productCode],
            ['品項名稱', selected.skuName === selected.productName ? null : selected.skuName],
            ['品項代碼', selected.skuCode], ['品牌', selected.brand],
            ['主要規格', selected.specifications || selected.specificationSummary],
            ['基本單位', selected.unit], ['序號管理', selected.serialRequired ? '需要序號' : '不需要序號']
        ] : [];
        summary(form.querySelector('[data-receive-selection-summary]'), fields);
        setPickerValue('ReceiveUnitId', selected?.unitId, selected?.unit);
        page.querySelector('[data-receive-reselect]').hidden = !selected;
        const serial = form.elements.SerialNumber;
        serial.disabled = !selected?.serialRequired;
        serial.required = !serial.disabled;
        form.querySelector('[data-receive-serial]').classList.toggle('hidden', serial.disabled);
        if (serial.disabled) serial.value = '';
    }

    function handleError(error, scope = form) {
        const field = error.result?.field;
        if (field) {
            const target = setError(scope, field, error.message);
            validationToast();
            target?.focus();
        } else toast(error.message);
    }

    async function selectSku(id) {
        const result = await latest('selection', 'Selection', { query: { id } });
        if (!result) return false;
        if (number(skuId.value) !== id) return false;
        selected = { ...result.selection, specifications: result.specifications };
        skuId.value = String(selected.id);
        document.getElementById('ReceiveSkuId_PickerText').value = selected.skuCode + ' ' + (selected.skuName ?? '');
        setError(form, 'Selection', '');
        renderSelection();
        return true;
    }

    function afterPicker() {
        return picker.classList.contains('open') ? new Promise(resolve => picker.addEventListener('hidden', resolve, { once: true }))
            : Promise.resolve();
    }

    function ask(title, message, button, details = [], cancelText = "取消") {
        if (pendingConfirmation) return Promise.resolve(false);
        dialog.querySelector('.kt-modal-title').textContent = title;
        dialog.querySelector('[data-receive-confirm-message]').textContent = message;
        confirmButton.textContent = button;
        cancelButton.textContent = cancelText;
        summary(dialog.querySelector('[data-receive-confirm-summary]'), details);
        confirmButton.disabled = cancelButton.disabled = true;
        return new Promise(resolve => {
            let accepted = false;
            pendingConfirmation = () => { accepted = true; modal().hide(); };
            dialog.addEventListener('shown', () => { confirmButton.disabled = cancelButton.disabled = false; }, { once: true });
            dialog.addEventListener('hidden', () => { pendingConfirmation = null; resolve(accepted); }, { once: true });
            modal().show();
        });
    }

    skuId.addEventListener('change', async () => {
        const id = number(skuId.value);
        await afterPicker();
        if (number(skuId.value) !== id) return;
        if (id !== selected?.id) {
            form.elements.SerialNumber.value = '';
            setPickerValue('ReceiveUnitId');
            for (const key of ['Selection', 'SerialNumber', 'UnitId', 'Quantity', 'UnitCost']) setError(form, key, '');
        }
        if (!id) {
            requests.get('selection')?.abort();
            selected = null;
            renderSelection();
            return;
        }
        const restore = () => {
            skuId.value = selected?.id ?? '';
            document.getElementById('ReceiveSkuId_PickerText').value = selected ? selected.skuCode + ' ' + (selected.skuName ?? '') : '';
        };
        try { await selectSku(id); }
        catch (error) {
            if (number(skuId.value) !== id) return;
            restore(); renderSelection(); handleError(error);
        }
    });

    function pickerLabel(id) {
        return document.getElementById(id + '_PickerText').value;
    }

    function setPickerValue(id, value, text) {
        document.getElementById(id).value = value ?? '';
        document.getElementById(id + '_PickerText').value = text ?? '';
    }

    let previousWarehouse = '', placementLoading = false;
    const useBin = () => read(form, 'PlacementMode') === 'bin';
    function syncStorage() {
        const bin = useBin();
        form.querySelector('[data-receive-direct-placement]').classList.toggle('hidden', bin);
        form.querySelector('[data-receive-bin-placement]').classList.toggle('hidden', !bin);
        document.getElementById('ReceiveWarehouseId_PickerText').disabled = bin;
        document.getElementById('ReceiveLocationId_PickerText').disabled = bin || !form.elements.WarehouseId.value;
        document.getElementById('ReceiveBinId_PickerText').disabled = !bin;
        document.getElementById('receive-bin-warehouse').value = bin ? pickerLabel('ReceiveWarehouseId') : '';
        document.getElementById('receive-bin-location').value = bin ? pickerLabel('ReceiveLocationId') : '';
    }

    function clearPlacement() {
        setPickerValue('ReceiveWarehouseId');
        setPickerValue('ReceiveLocationId');
        previousWarehouse = '';
    }

    form.addEventListener('input', clearFieldError);
    form.addEventListener('change', clearFieldError);
    form.querySelectorAll('[name="PlacementMode"]').forEach(field => field.addEventListener('change', () => {
        requests.get('binPlacement')?.abort();
        placementLoading = false;
        setPickerValue('ReceiveBinId');
        clearPlacement();
        for (const key of ['WarehouseId', 'LocationId', 'BinId']) setError(form, key, '');
        syncStorage();
    }));
    form.elements.WarehouseId.addEventListener('change', () => {
        const nextWarehouse = form.elements.WarehouseId.value;
        if (previousWarehouse !== nextWarehouse) {
            setPickerValue('ReceiveLocationId');
            setError(form, 'LocationId', '');
        }
        previousWarehouse = nextWarehouse;
        syncStorage();
    });
    form.elements.BinId.addEventListener('change', async () => {
        if (!useBin()) return;
        const id = form.elements.BinId.value;
        clearPlacement();
        syncStorage();
        if (!id) {
            requests.get('binPlacement')?.abort();
            placementLoading = false;
            return;
        }
        placementLoading = true;
        try {
            const placement = await latest('binPlacement', 'BinPlacement', { query: { id } });
            if (!placement || !useBin() || form.elements.BinId.value !== id) return;
            setPickerValue('ReceiveBinId', id, placement.code);
            setPickerValue('ReceiveWarehouseId', placement.warehouseId, placement.warehouseName);
            setPickerValue('ReceiveLocationId', placement.locationId, placement.locationName);
            setError(form, 'BinId', '');
        } catch (error) {
            if (!useBin() || form.elements.BinId.value !== id) return;
            setPickerValue('ReceiveBinId');
            handleError(error, form);
        } finally {
            if (!requests.has('binPlacement')) placementLoading = false;
            syncStorage();
        }
    });
    syncStorage();
    confirmButton.addEventListener('click', () => pendingConfirmation?.());

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (posting || pendingConfirmation || placementLoading) return;
        const item = selected;
        if (!item || item.id !== number(skuId.value)) {
            setError(form, 'Selection', '請選取入庫品項。')?.focus();
            return validationToast();
        }
        if (!validate(form)) return;
        if (useBin() && (!read(form, 'BinId') || !read(form, 'LocationId'))) {
            setError(form, 'BinId', '請選取已定位且可入庫的箱子。')?.focus();
            return validationToast();
        }
        const required = { UnitId: '請重新選取品項以帶入基本單位。', WarehouseId: '請選取倉庫。', LocationId: '請選取儲位。',
            Source: '請選取入庫來源。', ReceiveDate: '請選取有效的入庫日期。' };
        let firstMissing;
        for (const [key, message] of Object.entries(required)) {
            const raw = read(form, key);
            const valid = key === 'ReceiveDate' ? /^\d{4}-\d{2}-\d{2}$/.test(raw) : Boolean(raw);
            if (!valid) {
                const target = setError(form, key, message);
                if (!firstMissing && !target?.disabled) firstMissing = target;
            }
        }
        if (Object.keys(required).some(key => !read(form, key) ||
            key === 'ReceiveDate' && !/^\d{4}-\d{2}-\d{2}$/.test(read(form, key)))) {
            firstMissing?.focus();
            return validationToast();
        }
        const input = {
            operationId: read(form, 'OperationId'), skuId: item.id,
            quantity: read(form, 'Quantity').trim(), unitId: number(read(form, 'UnitId')), receiveDate: read(form, 'ReceiveDate'), warehouseId: number(read(form, 'WarehouseId')),
            locationId: number(read(form, 'LocationId')), binId: useBin() ? number(read(form, 'BinId')) : null, source: read(form, 'Source'),
            remark: value(form, 'Remark'), serialNumber: value(form, 'SerialNumber'), unitCost: value(form, 'UnitCost')
        };
        const details = [
            ['物料', item.productName], ['品項代碼', item.skuCode],
            ['品項／規格', item.skuName || item.specifications || item.specificationSummary],
            ['數量', input.quantity], ['單位', pickerLabel('ReceiveUnitId')], ['入庫日期', input.receiveDate],
            ['倉庫', pickerLabel('ReceiveWarehouseId')], ['入庫位置', pickerLabel('ReceiveLocationId')],
            ['箱子', input.binId === null ? '不放箱子' : pickerLabel('ReceiveBinId')], ['入庫來源', pickerLabel('ReceiveSource')],
            ['序號', input.serialNumber], ['單位成本', input.unitCost], ['備註', input.remark]
        ];
        const confirmedSnapshot = pageSnapshot();
        if (!await ask('確認入庫', '請核對本次入庫資料。', '確認入庫', details)) return;
        if (pageSnapshot() !== confirmedSnapshot) {
            toast('表單已變更，請重新檢查入庫摘要。');
            return;
        }
        posting = true;
        form.inert = true;
        reviewButton.disabled = true;
        reviewButton.setAttribute('aria-busy', 'true');
        reviewButton.textContent = '入庫處理中…';
        try {
            const result = await api(page.dataset.postAction, { body: input });
            leaving = true;
                selected = null;
            location.assign(result.url);
        } catch (error) {
            form.inert = false;
            const result = error.result;
            if (result?.field === 'BinId') {
                setPickerValue('ReceiveBinId');
                clearPlacement();
                syncStorage();
            }
            handleError(error);
        } finally {
            posting = false;
            form.inert = false;
            reviewButton.disabled = false;
            reviewButton.removeAttribute('aria-busy');
            reviewButton.textContent = '檢查入庫摘要';
        }
    });

    window.addEventListener('beforeunload', event => {
        if (!leaving && (dirty() || posting)) { event.preventDefault(); event.returnValue = ''; }
    });
    document.addEventListener('click', async event => {
        const anchor = event.target.closest('a[href]');
        if (!anchor || anchor.target === '_blank' || anchor.hasAttribute('download') || anchor.getAttribute('href')?.startsWith('#')) return;
        const target = new URL(anchor.href, location.href);
        if (target.origin !== location.origin || (target.pathname === location.pathname && target.search === location.search && target.hash)) return;
        if (leaving || !dirty() && !posting) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (!posting && await ask('確認離開', '尚有未儲存的變更，確定要離開嗎？', '捨棄並繼續')) {
            leaving = true;
            location.assign(target.href);
        }
    }, true);
})();

