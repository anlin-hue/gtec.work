(() => {
    const root = document.querySelector('[data-company-documents-root]');
    const items = document.querySelector('[data-company-documents-items]');
    const sentinel = document.querySelector('[data-company-documents-sentinel]');
    const loading = document.querySelector('[data-company-documents-loading]');
    if (!root || !items || !sentinel) return;

    const rootSelect = document.querySelector('[data-company-documents-root-select]');
    rootSelect?.addEventListener('change', () => {
        const target = new URL('/Pwa/CompanyDocuments', window.location.origin);
        target.searchParams.set('rootCategoryId', rootSelect.value);
        window.location.assign(`${target.pathname}${target.search}`);
    });

    let page = Number(root.dataset.companyDocumentsPage || '1');
    let hasMore = root.dataset.companyDocumentsHasMore === 'true';
    let busy = false;

    const url = new URL(window.location.href);
    const rootCategoryId = root.dataset.companyDocumentsRoot;
    const categoryId = url.searchParams.get('categoryId') || '';
    const keyword = url.searchParams.get('keyword') || '';

    async function loadMore() {
        if (!hasMore || busy) return;
        busy = true;
        if (loading) loading.hidden = false;
        try {
            const nextPage = page + 1;
            const endpoint = new URL('/Pwa/CompanyDocuments/Items', window.location.origin);
            endpoint.searchParams.set('rootCategoryId', rootCategoryId);
            endpoint.searchParams.set('pageIndex', String(nextPage));
            if (categoryId) endpoint.searchParams.set('categoryId', categoryId);
            if (keyword) endpoint.searchParams.set('keyword', keyword);
            if (url.searchParams.get('support') === 'true') endpoint.searchParams.set('support', 'true');

            const response = await fetch(endpoint, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            const html = await response.text();
            items.insertAdjacentHTML('beforeend', html);
            page = nextPage;
            root.dataset.companyDocumentsPage = String(page);
            hasMore = response.headers.get('X-PWA-Has-More') === 'true';
            root.dataset.companyDocumentsHasMore = String(hasMore);

            window.KTAccordion?.createInstances?.();
            if (window.KTMenu?.createInstances) window.KTMenu.createInstances();
        } catch (error) {
            console.error('公司文件載入失敗', error);
            hasMore = false;
        } finally {
            busy = false;
            if (loading) loading.hidden = true;
        }
    }

    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) loadMore();
    }, { rootMargin: '300px 0px' });
    observer.observe(sentinel);
})();
