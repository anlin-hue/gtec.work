(() => {
    const bag = document.querySelector('[data-material-cart-bag]');
    const addForm = document.getElementById('material-cart-add');
    if (!bag || !addForm) return;
    const entries = [bag, ...document.querySelectorAll('[data-material-cart-footer="true"]')];
    let refreshVersion = 0;

    function showCount(count) {
        for (const entry of entries) {
            const badge = entry.querySelector('[data-material-cart-badge]');
            badge.textContent = count;
            badge.hidden = count === 0;
            entry.setAttribute('aria-label', count ? '購物車，' + count + ' 個品項' : '購物車');
        }
    }

    document.addEventListener('material-cart-count', event => {
        ++refreshVersion;
        showCount(event.detail);
    });

    async function refresh() {
        const version = ++refreshVersion;
        try {
            const response = await fetch(bag.dataset.countUrl, { cache: 'no-store' });
            if (!response.ok) return;
            const data = await response.json();
            if (version === refreshVersion) showCount(data.count);
        } catch { /* The cart route stays usable if the count request fails. */ }
    }

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-cart-add]');
        if (!button || addForm.dataset.busy === 'true') return;
        addForm.elements.skuId.value = button.dataset.cartAdd;
        addForm.elements.quantity.value = '1';
        addForm.querySelector('[data-cart-item-name]').textContent = button.dataset.cartName;
        addForm.querySelector('[data-cart-stock-note]').hidden = button.dataset.cartZero !== 'true';
        addForm.querySelector('[data-cart-error]').textContent = '';
        document.getElementById('material-cart-modal-open').click();
    });

    document.addEventListener('submit', async event => {
        const form = event.target;
        if (form !== addForm && !form.matches('[data-cart-line]')) return;
        event.preventDefault();
        if (form.dataset.busy === 'true') return;
        form.dataset.busy = 'true';
        const body = new FormData(form);
        if (event.submitter?.value) body.set('action', event.submitter.value);
        if (body.get('action') === 'remove') body.set('quantity', '0');
        const status = form === addForm ? form.querySelector('[data-cart-error]') : document.querySelector('[data-cart-page-status]');
        const submit = form === addForm ? form.querySelector('[type=submit]') : event.submitter;
        const updateText = submit && !submit.classList.contains('kt-btn-icon');
        const originalText = updateText ? submit.textContent : null;
        if (form !== addForm) status.textContent = '儲存中…';
        const quantity = form.elements.quantity;
        const expected = form.elements.namedItem('expectedQuantity');
        quantity.readOnly = true;
        if (submit) {
            submit.disabled = true;
            if (updateText) submit.textContent = '處理中…';
            form.setAttribute('aria-busy', 'true');
        }
        try {
            const response = await fetch(form.getAttribute('action'), { method: 'POST', body, headers: { Accept: 'application/json' } });
            const data = await response.json();
            if (!response.ok || response.redirected) {
                if (response.status === 409 && expected && typeof data.quantity === 'string') expected.value = data.quantity;
                throw new Error(data.message || '操作失敗，請重試。');
            }
            if (expected && body.get('action') === 'update') expected.value = quantity.value;
            ++refreshVersion;
            showCount(data.count);
            if (form === addForm) document.querySelector('#material-cart-modal [data-kt-modal-dismiss]').click();
            else {
                status.textContent = '領料車已更新。';
                if (body.get('action') === 'remove') form.closest('[data-cart-row]').remove();
                document.querySelector('[data-cart-empty]').hidden = data.count !== 0;
            }
        } catch (error) {
            if (expected) quantity.value = expected.value;
            status.textContent = error instanceof SyntaxError ? '操作失敗，請重試。' : error.message;
        } finally {
            if (submit) {
                submit.disabled = false;
                if (updateText) submit.textContent = originalText;
                form.removeAttribute('aria-busy');
            }
            quantity.readOnly = false;
            delete form.dataset.busy;
        }
    });

    window.addEventListener('pageshow', refresh);
    window.addEventListener('focus', refresh);
})();
