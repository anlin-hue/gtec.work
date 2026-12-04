(() => {
    const picked = document.getElementById('sku-create-product');
    picked?.addEventListener('change', () => {
        if (/^[1-9]\d*$/.test(picked.value))
            location.assign(document.querySelector('[data-sku-create-pick]').dataset.createUrl.replace(/0$/, picked.value));
    });

    const success = document.querySelector('[data-sku-success]');
    if (success) window.gtecShowToast?.({ type: 'success', message: success.textContent.trim() });
    const form = document.querySelector('[data-sku-create]');
    if (!form) return;
    const anchors = [...form.parentElement.querySelectorAll('[data-kt-scrollspy-anchor]')];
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
    const name = form.elements.Name;
    const auto = form.querySelector('input[type=checkbox][name=AutoGenerate]');
    const suggested = form.querySelector('[data-sku-create-suggested]');
    const message = form.querySelector('[data-sku-create-message]');
    let timer, request, generation = 0;
    async function preview(version) {
        request = new AbortController();
        const payload = new URLSearchParams();
        for (const [key, value] of new FormData(form)) if (typeof value === 'string') payload.append(key, value);
        try {
            const response = await fetch(form.dataset.previewUrl, { method: 'POST', body: payload, signal: request.signal });
            const result = await response.json();
            if (version !== generation) return;
            suggested.textContent = result.suggested ? '建議名稱：' + result.suggested : '';
            message.textContent = result.duplicate || result.message || (result.similar ? '已有相似規格，請核對品項。' : '');
            if (auto.checked && result.suggested) name.value = result.suggested;
        } catch (error) {
            if (error.name !== 'AbortError' && version === generation) message.textContent = '無法檢查建議名稱，儲存時會重新驗證。';
        }
    }
    function schedule() {
        name.readOnly = auto.checked;
        clearTimeout(timer);
        request?.abort();
        const version = ++generation;
        timer = setTimeout(() => preview(version), 300);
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
    form.addEventListener('input', schedule);
    form.addEventListener('change', schedule);
    new MutationObserver(schedule).observe(form.querySelector('[data-attribute-rows]'), { childList: true });
    const submit = form.querySelector('button[type=submit]');
    const errors = form.querySelector('[data-sku-create-submit-errors]');
    const feedback = [...form.querySelectorAll('[data-valmsg-for]')];
    function showErrors(items) {
        errors.replaceChildren();
        for (const [key, messages] of Object.entries(items)) {
            const field = form.elements.namedItem(key) || form.querySelector(
                '[data-attribute-row] [name^="' + CSS.escape(key) + '."]:not([type=hidden])');
            const message = feedback.find(node => node.dataset.valmsgFor === key) ||
                field?.closest?.('.kt-form-item')?.querySelector('[data-valmsg-for]');
            if (message && key) {
                message.textContent = messages.join(' ');
                const control = field?.type === 'hidden' ? document.getElementById(field.id + '_PickerText') : field;
                if (control?.setAttribute) {
                    control.setAttribute('aria-invalid', 'true');
                    control.classList.add('border-destructive');
                    control.closest('div.kt-input')?.classList.add('border-destructive');
                }
                continue;
            }
            const alert = document.createElement('p');
            alert.className = 'kt-alert kt-alert-destructive';
            alert.textContent = messages.join(' ');
            errors.append(alert);
        }
        (form.querySelector('[aria-invalid="true"]') || errors.firstElementChild)?.scrollIntoView({ block: 'center' });
    }
    function clearField(event) {
        const field = event.target;
        const control = field.type === 'hidden' ? document.getElementById(field.id + '_PickerText') : field;
        if (control?.getAttribute('aria-invalid') !== 'true') return;
        control.removeAttribute('aria-invalid');
        control.classList.remove('border-destructive');
        control.closest('div.kt-input')?.classList.remove('border-destructive');
        const message = control.closest('.kt-form-item')?.querySelector('[data-valmsg-for]');
        if (message) message.textContent = '';
    }
    form.addEventListener('input', clearField);
    form.addEventListener('change', clearField);
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (submit.disabled || form.querySelector('[data-photo-checking]')) return;
        submit.disabled = true;
        errors.replaceChildren();
        const missing = Object.fromEntries([...form.querySelectorAll('[required]')]
            .filter(field => field.name && !field.checkValidity()).map(field => [field.name, [field.validationMessage]]));
        if (Object.keys(missing).length) {
            showErrors(missing);
            submit.disabled = false;
            return;
        }
        try {
            const response = await fetch(form.action, {
                method: 'POST', headers: { Accept: 'application/json' }, body: new FormData(form)
            });
            const result = await response.json();
            if (!response.ok && result.errors) {
                showErrors(result.errors);
                submit.disabled = false;
                return;
            }
            if (!response.ok || !result.redirectUrl) throw new Error(result.message || '品項未能完成儲存。');
            location.assign(result.redirectUrl);
            return;
        } catch (error) {
            showErrors({ '': [error.message] });
            submit.disabled = false;
        }
    });
    schedule();
})();
