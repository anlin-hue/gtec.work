(() => {
    const root = document.getElementById('pwa-material-product');
    if (!root) return;

    const back = document.getElementById('pwa-header-back');
    if (back) back.href = root.dataset.returnUrl;

    const list = root.querySelector('[data-product-skus]');
    const template = root.querySelector('[data-product-sku-template]');
    const more = root.querySelector('[data-product-more]');
    const add = document.querySelector('[data-product-add]');
    const loading = root.querySelector('[data-product-loading]');
    const status = document.querySelector('[data-product-status]');
    const scroller = document.getElementById('content');
    const storageKey = 'gtec-pwa-sku-selection:' + root.dataset.cartUser + ':' + root.dataset.productId;
    const rows = new Map();
    let draft;
    let page = 1;
    let fetching = false;
    let saving = false;
    let hasMore = true;
    try { draft = JSON.parse(sessionStorage.getItem(storageKey)); } catch { /* The page can operate without browser storage. */ }
    const selectedIds = new Set(draft?.selectedIds || []);
    draft ||= { pages: 1, top: 0 };
    const restorePages = draft.pages;
    const restoreTop = draft.top;

    function remember() {
        try {
            draft.top = scroller?.scrollTop || 0;
            draft.pages = Math.max(1, page - 1);
            sessionStorage.setItem(storageKey, JSON.stringify({ ...draft, selectedIds: [...selectedIds] }));
        } catch { /* A storage quota cannot prevent submitting a visible draft. */ }
    }

    function selectedRows() {
        return [...rows.values()].filter(row => row.active && row.check.checked);
    }

    function renderControls() {
        const count = selectedRows().length;
        add.disabled = saving || count === 0;
        add.textContent = count ? '加入購物車（' + count + '）' : '加入購物車';
    }

    function notice(message) {
        status.textContent = message;
        status.hidden = !message;
    }

    function render(item) {
        if (rows.has(item.id)) return;
        const fragment = template.content.cloneNode(true);
        const check = fragment.querySelector('[data-sku-select]');
        const added = fragment.querySelector('[data-sku-added]');
        const name = item.skuName || item.skuCode;
        fragment.firstElementChild.dataset.skuId = item.id;
        fragment.querySelector('[data-sku-name]').textContent = name;
        fragment.querySelector('[data-sku-code]').textContent = item.skuCode;
        fragment.querySelector('[data-sku-unit]').textContent = item.unit;
        fragment.querySelector('[data-sku-match]').hidden = !item.matched;
        fragment.querySelector('[data-sku-disabled]').hidden = item.active;
        window.GTecPwaMaterialPhoto.show(fragment.querySelector('[data-material-photo]'), item.photo);
        added.hidden = !item.inCart;
        check.setAttribute('aria-label', '選取 ' + name + '（' + item.skuCode + '）');
        check.checked = item.active && selectedIds.has(item.id);
        check.disabled = !item.active || saving;
        rows.set(item.id, { id: item.id, active: item.active, check, added });
        check.addEventListener('change', () => {
            if (check.checked) selectedIds.add(item.id);
            else selectedIds.delete(item.id);
            notice('');
            remember();
            renderControls();
        });
        check.addEventListener('keydown', event => {
            if (event.key !== 'Enter') return;
            event.preventDefault();
            if (!event.repeat) check.click();
        });
        list.append(fragment);
    }

    async function load() {
        if (fetching || !hasMore || saving) return;
        fetching = true;
        more.disabled = true;
        loading.textContent = '載入品項中…';
        const params = new URLSearchParams({ page });
        if (root.dataset.matchedSku) params.set('matchedSkuId', root.dataset.matchedSku);
        try {
            const response = await fetch(root.dataset.skuUrl + '?' + params, { headers: { Accept: 'application/json' } });
            if (!response.ok || response.redirected) throw new Error();
            const data = await response.json();
            data.items.forEach(render);
            page++;
            hasMore = data.hasMore;
            more.hidden = !hasMore;
            loading.textContent = rows.size ? '' : '這個物料尚無規格品項。';
            renderControls();
        } catch {
            loading.textContent = '無法載入規格品項，請重試。';
            more.hidden = false;
        } finally {
            fetching = false;
            more.disabled = false;
        }
    }

    function lock(value) {
        saving = value;
        for (const row of rows.values()) {
            row.check.disabled = value || !row.active;
        }
        renderControls();
    }

    add.addEventListener('click', async () => {
        if (saving) return;
        const selected = selectedRows();
        if (!selected.length) return;
        lock(true);
        notice('儲存中…');
        try {
            const response = await fetch(root.dataset.cartSetUrl, {
                method: 'POST', headers: { Accept: 'application/json', 'Content-Type': 'application/json',
                    RequestVerificationToken: root.querySelector('[name=__RequestVerificationToken]').value },
                body: JSON.stringify({ productId: Number(root.dataset.productId), skuIds: selected.map(row => row.id) })
            });
            const data = await response.json().catch(() => null);
            if (!response.ok || !Number.isInteger(data?.count)) throw new Error(data?.message || '無法更新領料車，請重試。');
            for (const row of selected) {
                row.added.hidden = false;
                row.check.checked = false;
                selectedIds.delete(row.id);
            }
            notice('已確認 ' + selected.length + ' 筆選取品項。');
            document.dispatchEvent(new CustomEvent('material-cart-count', { detail: data.count }));
            remember();
        } catch (error) {
            notice(error.message);
        } finally {
            lock(false);
        }
    });

    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) void load();
    }, { root: scroller, rootMargin: '0px 0px 120px' });
    if (more) observer.observe(more);
    more.addEventListener('click', load);
    window.addEventListener('pagehide', remember);
    void (async () => {
        await load();
        while (page <= restorePages && hasMore) {
            const before = page;
            await load();
            if (page === before) break;
        }
        if (scroller && restoreTop > 0) scroller.scrollTop = restoreTop;
    })();
})();
