(() => {
    'use strict';

    const footer = document.querySelector('[data-pwa-announcement-footer="true"]');
    const list = document.getElementById('pwa-announcement-items');
    const sentinel = footer?.querySelector('[data-pwa-announcement-sentinel]');
    const loadingIndicator = footer?.querySelector('[data-pwa-announcement-loading]');
    const count = footer?.querySelector('[data-pwa-announcement-count="true"]');
    const complete = footer?.querySelector('[data-pwa-announcement-complete="true"]');

    if (!footer || !list || !sentinel) return;

    let page = Number(footer.dataset.currentPage || '1');
    const pageSize = Number(footer.dataset.pageSize || '12');
    const totalCount = Number(footer.dataset.totalCount || '0');
    const keyword = footer.dataset.keyword || '';
    const categoryCode = footer.dataset.categoryCode || '';
    let hasMore = footer.dataset.hasMore === 'true';
    let loading = false;

    const updateState = () => {
        const shown = Math.min(page * pageSize, totalCount);
        if (count) count.textContent = `已顯示 ${shown} / ${totalCount} 筆`;
        if (complete) complete.hidden = hasMore;
    };

    async function loadMore() {
        if (!hasMore || loading) return;

        loading = true;
        if (loadingIndicator) loadingIndicator.hidden = false;

        const nextPage = page + 1;
        const params = new URLSearchParams({
            PageIndex: String(nextPage),
            PageSize: String(pageSize)
        });
        if (keyword) params.set('Keyword', keyword);
        if (categoryCode) params.set('CategoryCode', categoryCode);

        try {
            const response = await fetch(`/Pwa/Announcements/Items?${params.toString()}`, {
                credentials: 'same-origin',
                cache: 'no-store',
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!response.ok) throw new Error(`HTTP ${response.status}`);

            const html = await response.text();
            list.insertAdjacentHTML('beforeend', html);
            page = nextPage;
            footer.dataset.currentPage = String(page);
            hasMore = page * pageSize < totalCount;
            footer.dataset.hasMore = String(hasMore);
            updateState();

            if (window.KTMenu?.createInstances) window.KTMenu.createInstances();
        } catch (error) {
            console.error('PWA announcement lazy loading failed.', error);
            hasMore = false;
            if (complete) {
                complete.hidden = false;
                complete.textContent = '載入失敗，請重新整理後再試。';
            }
        } finally {
            loading = false;
            if (loadingIndicator) loadingIndicator.hidden = true;
        }
    }

    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) loadMore();
    }, { rootMargin: '300px 0px' });

    observer.observe(sentinel);
    updateState();
})();
