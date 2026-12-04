(() => {
    const root = document.querySelector('[data-pwa-vendors-page]');
    const items = document.querySelector('[data-pwa-vendors-items]');
    const sentinel = document.querySelector('[data-pwa-vendors-sentinel]');
    const loading = document.querySelector('[data-pwa-vendors-loading]');
    const count = document.querySelector('[data-pwa-vendors-count]');
    if (!root || !items || !sentinel) return;

    let page = Number(root.dataset.pwaVendorsPage || '1');
    let hasMore = root.dataset.pwaVendorsHasMore === 'true';
    let busy = false;
    const current = new URL(window.location.href);

    const toast = (type, message) => {
        if (typeof window.gtecShowToast === 'function') {
            window.gtecShowToast({ type, message });
        }
    };

    async function copyText(text) {
        if (navigator.clipboard?.writeText) {
            await navigator.clipboard.writeText(text);
            return;
        }

        const textarea = document.createElement('textarea');
        textarea.value = text;
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        document.body.appendChild(textarea);
        textarea.select();
        const copied = document.execCommand('copy');
        textarea.remove();
        if (!copied) throw new Error('copy failed');
    }

    async function shareVendor(button) {
        const card = button.closest('[data-pwa-vendor-card]');
        const source = card?.querySelector('[data-pwa-vendor-share-text]');
        const text = source?.value?.trim();
        if (!text) return;

        if (navigator.share) {
            try {
                await navigator.share({ title: '供應商聯絡資料', text });
                return;
            } catch (error) {
                if (error?.name === 'AbortError') return;
            }
        }

        try {
            await copyText(text);
            toast('info', '此裝置無法開啟系統分享，供應商資料已複製。');
        } catch {
            toast('destructive', '無法分享或複製供應商資料，請稍後再試。');
        }
    }

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-pwa-vendor-share]');
        if (!button) return;
        shareVendor(button);
    });

    async function loadMore() {
        if (!hasMore || busy) return;
        busy = true;
        if (loading) loading.hidden = false;
        try {
            const nextPage = page + 1;
            const endpoint = new URL('/Pwa/Vendors/Items', window.location.origin);
            ['keyword', 'categoryCodeId', 'contactKeyword', 'isActive'].forEach(key => {
                const value = current.searchParams.get(key);
                if (value) endpoint.searchParams.set(key, value);
            });
            endpoint.searchParams.set('pageIndex', String(nextPage));

            const response = await fetch(endpoint, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            items.insertAdjacentHTML('beforeend', await response.text());
            page = nextPage;
            root.dataset.pwaVendorsPage = String(page);
            hasMore = response.headers.get('X-PWA-Has-More') === 'true';
            root.dataset.pwaVendorsHasMore = String(hasMore);
            const total = response.headers.get('X-PWA-Total-Count');
            if (count && total) count.textContent = `${total} 筆`;
        } catch (error) {
            console.error('供應商清單載入失敗', error);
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
