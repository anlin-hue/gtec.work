(function () {
    'use strict';
    document.addEventListener('DOMContentLoaded', function () {
        const download = document.querySelector('[data-opening-details-download]');
        const toggle = document.querySelector('.gtec-page-navigation [data-gtec-page-sidebar-toggle="true"]');
        // Keep the existing Layout-created button and its handler; arrange the
        // Details-only icon group as Toggle / Download / List.
        if (download && toggle?.parentElement) toggle.parentElement.insertBefore(download, toggle.nextSibling);
    });
    document.addEventListener('click', function (event) {
        const close = event.target.closest('[data-opening-alert-close="true"]');
        if (!close) return;
        const alert = close.closest('[data-opening-light-alert="true"]');
        if (!alert || alert.dataset.openingBlocking === 'true') return;
        event.preventDefault(); event.stopPropagation();
        alert.hidden = true;
    });
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || form.method.toLowerCase() !== 'post' || event.defaultPrevented) return;
        if (window.jQuery && window.jQuery.fn.valid && !window.jQuery(form).valid()) return;
        if (form.dataset.openingBusy === 'true') { event.preventDefault(); return; }
        form.dataset.openingBusy = 'true';
        window.GTecLoading?.show({ title: form.dataset.openingCreate === 'true' ? '正在儲存入庫草稿...' : '正在處理期初盤點...', message: '請稍候，完成後將顯示結果。' });
    });
    window.addEventListener('pageshow', function () {
        document.querySelectorAll('form[data-opening-busy]').forEach(form => delete form.dataset.openingBusy);
        window.GTecLoading?.hide();
    });
})();

// Creation-page behavior stays in the existing Edit workflow and script.
(function () {
    'use strict';
    const form = document.querySelector('form[data-opening-create="true"]');
    if (!form) return;
    const field = name => form.elements.namedItem(name);
    const warehouse = field('WarehouseId');
    const name = field('Name');
    const customized = field('NameCustomized');
    const next = field('NextStep');
    const picker = form.querySelector('[data-opening-warehouse]');
    const previewButton = form.querySelector('[data-opening-preview]');
    const previewFeedback = form.querySelector('[data-opening-preview-feedback]');
    const steps = Array.from(document.querySelectorAll('[data-opening-step]'));
    const actions = document.getElementById('inventory-form-actions');
    window.jQuery?.validator?.unobtrusive?.parse(form);
    const validator = window.jQuery?.fn.validate ? window.jQuery(form).validate() : null;
    if (validator) validator.settings.ignore = ':hidden:not(#WarehouseId)';
    let generation = 0;
    function valid() {
        const ok = validator ? validator.form() : form.checkValidity();
        if (!ok) {
            if (validator) validator.focusInvalid(); else form.reportValidity();
            if (!Number(warehouse.value)) picker?.focus();
        }
        return ok;
    }
    function selectStep(value) {
        next.value = value;
        steps.forEach(link => {
            const active = link.dataset.openingStep === value;
            link.classList.toggle('active', active);
            if (active) link.setAttribute('aria-current', 'step'); else link.removeAttribute('aria-current');
        });
    }
    function updatePreviewButton() {
        if (!previewButton) return;
        previewButton.disabled = Number(form.dataset.openingDraft) > 0 || !Number(warehouse.value);
        previewButton.title = Number(form.dataset.openingDraft) > 0 ? '已正式取號' : previewButton.disabled ? '請先選擇倉庫' : '預覽編號，正式編號以儲存成功為準';
    }
    function refreshDefaultName() {
        if (customized.value.toLowerCase() === 'true') return;
        const label = document.getElementById('WarehouseId_Text')?.value || '';
        const warehouseName = Number(warehouse.value) ? label.split(' / ').slice(1).join(' / ') : '';
        const source = field('Type').selectedOptions[0]?.text || '';
        name.value = (warehouseName ? warehouseName + '－' : '') + source + '－' + field('Date').value.replaceAll('-', '/');
    }
    async function preview() {
        if (Number(form.dataset.openingDraft)) return;
        const version = ++generation;
        document.getElementById('Code').value = '';
        if (previewFeedback) previewFeedback.textContent = '';
        updatePreviewButton();
        refreshDefaultName();
        if (!Number(warehouse.value)) return;
        if (previewButton) previewButton.disabled = true;
        try {
            const url = new URL(form.dataset.previewUrl, window.location.origin);
            url.search = new URLSearchParams({ warehouseId: warehouse.value, type: field('Type').value, date: field('Date').value });
            const response = await fetch(url, { headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error('Preview unavailable');
            const result = await response.json();
            if (version !== generation) return;
            document.getElementById('Code').value = result.code;
            document.getElementById('WarehouseId_Text').value = result.warehouseText;
            if (customized.value.toLowerCase() !== 'true') name.value = result.name;
        } catch (_) {
            if (version === generation) window.gtecShowToast?.({ type: 'destructive', message: '無法取得編號預覽，請稍後再試。' });
        } finally {
            if (version === generation) updatePreviewButton();
        }
    }
    updatePreviewButton();
    previewButton?.addEventListener('click', preview);
    name.addEventListener('input', () => { customized.value = 'true'; });
    warehouse.addEventListener('change', () => { if (validator) validator.element(warehouse); preview(); });
    field('Type').addEventListener('change', preview);
    field('Date').addEventListener('change', preview);
    // Focus opens the existing picker; suppress only the native click following
    // pointer-induced focus so the shared Drawer toggle is not invoked twice.
    let openedByPointerFocus = false;
    picker?.addEventListener('pointerdown', () => { openedByPointerFocus = document.activeElement !== picker; });
    picker?.addEventListener('focus', () => { picker.click(); });
    picker?.addEventListener('click', event => {
        if (event.isTrusted && openedByPointerFocus) { openedByPointerFocus = false; event.stopPropagation(); }
    });
    form.querySelector('[data-asset-picker-clear="true"]')?.addEventListener('click', event => {
        event.preventDefault(); event.stopPropagation();
        warehouse.value = '';
        if (picker) picker.value = '';
        warehouse.dispatchEvent(new Event('change', { bubbles: true }));
    });
    form.querySelector('[data-opening-warehouse-field]')?.addEventListener('click', event => {
        if (event.target === event.currentTarget) picker?.focus();
    });
    picker?.addEventListener('keydown', event => {
        if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); picker.click(); }
    });
    steps.forEach(link => link.addEventListener('click', event => {
        event.preventDefault(); event.stopPropagation();
        if (form.dataset.openingBusy === 'true') return;
        if (link.dataset.openingStep === 'basic') {
            selectStep('basic'); document.getElementById('inventory-basic-card').scrollIntoView({ behavior: 'smooth' }); return;
        }
        selectStep('execute'); actions.scrollIntoView({ behavior: 'smooth' }); actions.focus({ preventScroll: true });
    }));
    form.querySelector('button[type="submit"]')?.addEventListener('click', () => { next.value = 'basic'; });
    form.addEventListener('submit', event => {
        if (!valid()) { event.preventDefault(); selectStep('basic'); }
    });
    if (next.value === 'execute') {
        selectStep('execute'); actions.scrollIntoView(); actions.focus({ preventScroll: true });
    }
})();

// 661: collection-only enhancement; existing batch CRUD handlers remain unchanged.
(function () {
    'use strict';
    function initExcelCollection() {
        const toast = (message, type = 'destructive') => window.gtecShowToast?.({ type, message });
        const technicalMessage = data => data?.traceId
            ? `作業失敗，請稍後重試。錯誤追蹤碼：${data.traceId}`
            : '作業失敗，請稍後重試。';
        document.querySelectorAll('[data-excel-toast]').forEach(el => toast(el.dataset.excelToast, 'success'));
        document.addEventListener('click', function (event) {
            const close = event.target.closest('[data-excel-alert-close]');
            if (close) { event.preventDefault(); close.closest('[data-excel-alert]').hidden = true; }
        });
        document.querySelectorAll('[data-excel-download]').forEach(link => link.addEventListener('click', async function (event) {
            if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            try {
                const response = await fetch(link.href, { credentials: 'same-origin' });
                if (!response.ok) {
                    const data = await response.json().catch(() => null);
                    toast(technicalMessage(data)); return;
                }
                if (!response.headers.get('Content-Type')?.includes('spreadsheetml')) throw new Error();
                const blob = await response.blob(); const url = URL.createObjectURL(blob);
                const anchor = document.createElement('a'); anchor.href = url; anchor.download = link.dataset.downloadName || 'Excel.xlsx';
                document.body.appendChild(anchor); anchor.click(); anchor.remove(); window.setTimeout(() => URL.revokeObjectURL(url), 1000);
            } catch (_) { toast('檔案下載失敗，請稍後重試。'); }
        }));
        const form = document.querySelector('[data-excel-collection-form]'); if (!form) return;
        const input = form.querySelector('input[type="file"]'); const drop = form.querySelector('[data-excel-drop]');
        const info = form.querySelector('[data-excel-file-info]'); const error = form.querySelector('[data-excel-file-error]');
        const remove = form.querySelector('[data-excel-remove]'); const submit = form.querySelector('[data-excel-submit]');
        const status = form.querySelector('[data-excel-upload-status]');
        const fileSummary = form.querySelector('[data-excel-file-summary]');
        const replace = form.querySelector('[data-excel-replace]'); let busy = false;
        function validate() {
            const file = input.files[0];
            error.textContent = !file ? '請選擇 .xlsx 檔案。' : input.files.length !== 1 || !/\.xlsx$/i.test(file.name) ? '只支援單一 .xlsx。' : file.size === 0 || file.size > 10 * 1024 * 1024 ? '檔案須大於 0 且不可超過 10 MB。' : '';
            input.setAttribute('aria-invalid', error.textContent ? 'true' : 'false');
            submit.disabled = busy || !!error.textContent;
            return !error.textContent;
        }
        function showFile() {
            const file = input.files[0]; info.textContent = file ? `${file.name} · ${(file.size / 1024).toFixed(1)} KB` : '';
            fileSummary.hidden = !file; status.hidden = true;
            form.querySelector('[data-excel-validation-summary]').hidden = true;
            if (file) validate(); else { error.textContent = ''; input.setAttribute('aria-invalid', 'false'); submit.disabled = true; }
        }
        input.addEventListener('change', showFile);
        replace.addEventListener('click', event => { event.preventDefault(); if (!busy) input.click(); });
        showFile();
        drop.addEventListener('click', event => { if (!busy && event.target !== input) input.click(); });
        drop.addEventListener('keydown', event => { if (!busy && event.target === drop && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); input.click(); } });
        drop.addEventListener('dragover', event => { event.preventDefault(); if (!busy) drop.classList.add('dz-drag-hover'); });
        drop.addEventListener('dragleave', () => drop.classList.remove('dz-drag-hover'));
        drop.addEventListener('drop', event => {
            event.preventDefault(); drop.classList.remove('dz-drag-hover'); if (busy) return;
            if (event.dataTransfer.files.length !== 1) { input.value = ''; showFile(); error.textContent = '只允許一個 .xlsx 檔案。'; return; }
            input.files = event.dataTransfer.files; showFile();
        });
        remove.addEventListener('click', event => { event.preventDefault(); if (!busy) { input.value = ''; showFile(); } });
        form.addEventListener('submit', async function (event) {
            event.preventDefault(); if (busy) return;
            if (!validate()) { drop.focus(); return; }
            form.querySelector('[data-excel-validation-summary]').hidden = true;
            const payload = new FormData(form); busy = true; submit.disabled = true; input.disabled = true; remove.disabled = true; replace.disabled = true;
            drop.classList.add('dz-processing'); status.hidden = false; status.innerHTML = '<i class="ki-filled ki-loading animate-spin" aria-hidden="true"></i><span>上傳／解析中，請稍候…</span>';
            try {
                const response = await fetch(form.action, { method: 'POST', body: payload, credentials: 'same-origin', headers: { 'Accept': 'application/json' } });
                const data = await response.json();
                if (response.status === 422) {
                    error.textContent = data.fieldErrors?.file || '請確認檔案。'; input.setAttribute('aria-invalid', 'true');
                    const errors = Object.values(data.fieldErrors || {}).flat();
                    if (errors.length > 1) { form.querySelector('[data-excel-summary-content]').textContent = errors.join('；'); form.querySelector('[data-excel-validation-summary]').hidden = false; }
                }
                else if (!response.ok) { toast(technicalMessage(data)); }
                else {
                    const target = new URL(form.dataset.excelIndexUrl + '#excel-session-list', window.location.href);
                    if (target.pathname === window.location.pathname && target.search === window.location.search) {
                        // A fragment-only navigation does not refresh the Session list or reset the busy form.
                        window.location.hash = target.hash;
                        window.location.reload();
                    } else {
                        window.location.assign(target.href);
                    }
                    return;
                }
            } catch (_) { toast('上傳失敗，請確認連線後重試。'); }
            busy = false; submit.disabled = !input.files.length || !/\.xlsx$/i.test(input.files[0].name) || input.files[0].size === 0 || input.files[0].size > 10 * 1024 * 1024; input.disabled = false; remove.disabled = false; replace.disabled = false; drop.classList.remove('dz-processing'); status.textContent = '待重試';
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initExcelCollection, { once: true });
    else initExcelCollection();
})();
