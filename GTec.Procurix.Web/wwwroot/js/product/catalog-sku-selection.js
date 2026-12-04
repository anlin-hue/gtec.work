(() => {
    const page = document.getElementById('product_detail_page');
    if (!page) return;

    const fragments = ['summary', 'selection', 'edit-product', 'edit-sku'];
    let pending;

    async function select(url, changedSku, scrollOnSelection = false) {
        pending?.abort();
        const request = new AbortController();
        pending = request;
        page.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { cache: 'no-store', signal: request.signal });
            if (!response.ok || response.redirected) throw new Error('Unable to load SKU selection.');
            const html = await response.text();
            if (request.signal.aborted) return;

            const next = new DOMParser().parseFromString(html, 'text/html');
            const currentPage = next.getElementById(page.id);
            if (!currentPage) throw new Error('Catalog detail is missing.');

            const updates = fragments.map(name => {
                const selector = `[data-catalog-${name}]`;
                const current = page.querySelector(selector);
                const replacement = currentPage.querySelector(selector);
                if (Boolean(current) !== Boolean(replacement)) throw new Error('Catalog tools changed.');
                return [current, replacement];
            });

            for (const [current, replacement] of updates) current?.replaceWith(replacement);
            if (changedSku && location.href !== url) history.pushState(null, '', url);
            if (changedSku) page.querySelector(`[data-catalog-sku="${changedSku}"]`)?.focus({ preventScroll: true });
            if (scrollOnSelection) {
                const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
                window.scrollTo({ top: 0, behavior: reduceMotion ? 'instant' : 'smooth' });
            }
        } catch {
            if (!request.signal.aborted) location.assign(url);
        } finally {
            if (pending === request) {
                pending = undefined;
                page.removeAttribute('aria-busy');
            }
        }
    }

    page.addEventListener('change', event => {
        const checkbox = event.target.closest('input[data-catalog-sku]');
        if (!checkbox) return;

        const selection = checkbox.closest('[data-catalog-selection]');
        for (const other of selection.querySelectorAll('input[data-catalog-sku]:checked')) {
            if (other !== checkbox) other.checked = false;
        }

        const path = checkbox.checked ? checkbox.dataset.catalogSkuUrl : selection.dataset.catalogProductUrl;
        void select(new URL(path, location.href).href, checkbox.dataset.catalogSku, checkbox.checked);
    });

    window.addEventListener('popstate', () => void select(location.href));
})();
