(() => {
    'use strict';
    const page = document.getElementById('product-create');
    const form = document.getElementById('product-create-form');
    const save = form.querySelector('[data-create-save]');
    const panel = form.querySelector('[data-create-candidates]');
    const list = panel.querySelector('[data-create-candidate-list]');
    const fields = ['ProductName', 'ProductCategoryId', 'ProductBrandId', 'ModelNumber'];
    const snapshot = () => JSON.stringify([...new FormData(form)]);
    const initial = snapshot();
    const anchors = [...page.querySelectorAll('[data-kt-scrollspy-anchor]')];
    const sections = anchors.map(anchor => document.querySelector(anchor.hash));
    function syncScrollSpyOffsets() {
        const inset = parseFloat(getComputedStyle(sections[0]).scrollMarginTop);
        const scroll = document.scrollingElement;
        const max = scroll.scrollHeight - scroll.clientHeight;
        const first = Math.max(0, sections[0].offsetTop - inset);
        const last = sections.at(-1).offsetTop - inset;
        const start = Math.min(first, max);
        const ratio = last > start ? Math.min(1, (max - start) / (last - start)) : 1;
        sections.forEach((section, index) => {
            const destination = Math.floor(start + Math.max(0, section.offsetTop - inset - start) * ratio);
            anchors[index].dataset.ktScrollspyAnchorOffset = section.offsetTop - destination;
        });
    }
    new ResizeObserver(syncScrollSpyOffsets).observe(form);
    window.addEventListener('resize', syncScrollSpyOffsets);
    syncScrollSpyOffsets();
    let submitting = false;
    let leaving = false;
    let request;
    let timer;
    let destination;

    function checkCandidates() {
        request?.abort();
        clearTimeout(timer);
        list.replaceChildren();
        panel.hidden = true;
        const query = new URLSearchParams();
        for (const key of fields) {
            const value = form.elements.namedItem(key).value.trim();
            if (value) query.set(key, value);
        }
        if (!query.has('ProductName')) return;
        const current = new AbortController();
        request = current;
        timer = setTimeout(async () => {
            try {
                const response = await fetch(page.dataset.candidateUrl + '?' + query, { signal: current.signal });
                if (!response.ok || response.redirected) return;
                const rows = await response.json();
                if (current.signal.aborted) return;
                for (const row of rows) {
                    const item = document.createElement('li');
                    const link = document.createElement('a');
                    link.href = page.dataset.detailUrl.replace(/\/0$/, '/' + row.id);
                    link.className = 'text-primary underline';
                    link.target = '_blank';
                    link.rel = 'noopener';
                    link.textContent = row.code + ' · ' + row.name;
                    if (row.isDeleted) item.textContent = link.textContent + ' · 已刪除，請聯絡物料管理者';
                    else item.append(link, row.exact ? ' · 完全相同' : ' · 相似');
                    list.append(item);
                }
                panel.hidden = rows.length === 0;
            } catch (error) {
                if (error.name !== 'AbortError') panel.hidden = true;
            }
        }, 300);
    }

    for (const key of fields) {
        const field = form.elements.namedItem(key);
        field.addEventListener(field.type === 'hidden' ? 'change' : 'input', checkCandidates);
    }

    const attributes = window.gtecProductAttributes(form.querySelector('[data-attribute-editor]'));
    attributes.picker.addEventListener('change', () => {
        if (attributes.picker.value && !attributes.add(attributes.picker.value))
            window.gtecShowToast?.({ type: 'destructive', message: '不可重複加入同一屬性。' });
        attributes.picker.value = '';
    });
    form.addEventListener('click', event => {
        const remove = event.target.closest('[data-remove-attribute]');
        if (!remove) return;
        remove.closest('[data-attribute-row]').remove();
        attributes.reindex();
    });

    form.addEventListener('submit', event => {
        if (submitting || form.querySelector("[data-photo-checking]")) {
            event.preventDefault();
            return;
        }
        const errors = {};
        for (const [key, message] of Object.entries({
            ProductName: '請輸入物料名稱。',
            ProductCategoryId: '請選擇物料分類。',
            BaseUnitId: '請選擇基本單位。'
        })) {
            const value = form.elements.namedItem(key).value.trim();
            if (!value || (key !== 'ProductName' && Number(value) <= 0)) errors[key] = message;
        }
        const validator = window.jQuery?.(form).data('validator');
        if (Object.keys(errors).length) {
            event.preventDefault();
            validator?.showErrors(errors);
            for (const [key, message] of Object.entries(errors)) {
                const target = form.querySelector('[data-valmsg-for="' + key + '"]');
                target.textContent = message;
                target.classList.remove('field-validation-valid');
                target.classList.add('field-validation-error');
            }
            return;
        }
        if (event.defaultPrevented) return;
        submitting = true;
        save.disabled = true;
        save.setAttribute('aria-busy', 'true');
        save.textContent = '儲存中…';
    });
    window.addEventListener('pageshow', () => {
        submitting = false;
        leaving = false;
        save.disabled = false;
        save.removeAttribute('aria-busy');
        save.textContent = '儲存';
    });

    const discard = document.getElementById('product-create-discard');
    const dirty = () => !leaving && !submitting && (snapshot() !== initial || Boolean(form.querySelector("[data-create-photo-files]").files.length));
    window.addEventListener('beforeunload', event => {
        if (dirty()) { event.preventDefault(); event.returnValue = ''; }
    });
    document.addEventListener('click', event => {
        const link = event.target.closest('a[href]');
        if (!link || !dirty() || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey ||
            link.target === '_blank' || link.hasAttribute('download') || link.getAttribute('href').startsWith('#')) return;
        event.preventDefault();
        destination = link.href;
        window.KTModal.getOrCreateInstance(discard).show();
    }, true);
    discard.querySelector('[data-create-discard]').addEventListener('click', () => {
        leaving = true;
        location.assign(destination);
    });
})();
