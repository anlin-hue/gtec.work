(() => {
    'use strict';

    const root = document.querySelector('[data-pwa-iso-center]');
    if (!root) return;

    const results = root.querySelector('[data-iso-results]');
    const overviewHost = root.querySelector('[data-iso-overview-host]');
    const listControls = root.querySelector('[data-iso-list-controls]');
    const listCard = root.querySelector('[data-iso-list-card]');
    const overviewTemplate = root.querySelector('[data-iso-overview-template]');
    const footer = root.querySelector('[data-iso-footer]');
    const count = root.querySelector('[data-iso-count]');
    const totalCountBadge = root.querySelector('[data-iso-total-count]');
    const loading = root.querySelector('[data-iso-loading]');
    const complete = root.querySelector('[data-iso-complete]');
    const sentinel = root.querySelector('[data-iso-sentinel]');
    const form = root.querySelector('[data-iso-search-form]');
    const keywordInput = root.querySelector('[data-iso-keyword]');
    const clearButton = root.querySelector('[data-iso-clear]');
    const typeSelect = root.querySelector('[data-iso-type]');
    const overviewButton = root.querySelector('[data-iso-overview-button]');
    const endpoints = {
        documents: '/Pwa/Iso/Documents/Items',
        forms: '/Pwa/Iso/Forms/Items',
        records: '/Pwa/Iso/Records/Items'
    };

    const states = new Map();
    let activeTab = root.dataset.initialTab || 'overview';
    let controller = null;

    const isWindows = () => {
        const platform = navigator.userAgentData?.platform || navigator.platform || '';
        return /windows/i.test(platform) || /windows/i.test(navigator.userAgent || '');
    };

    const stateFor = tab => states.get(tab) || { page: 0, total: 0, shown: 0, keyword: '', loaded: false, done: false, html: '', loading: false };

    const setBusy = busy => {
        loading.hidden = !busy;
    };

    const showToast = (type, message) => {
        window.gtecShowToast?.({ type, message });
    };

    const copyText = async text => {
        if (navigator.clipboard?.writeText && window.isSecureContext) {
            await navigator.clipboard.writeText(text);
            return;
        }

        const textarea = document.createElement('textarea');
        textarea.value = text;
        textarea.setAttribute('readonly', '');
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        textarea.style.pointerEvents = 'none';
        document.body.appendChild(textarea);
        textarea.select();

        const copied = document.execCommand('copy');
        textarea.remove();

        if (!copied) {
            throw new Error('Clipboard copy failed.');
        }
    };

    async function shareLink(title, url) {
        const shareUrl = new URL(url || window.location.href, window.location.origin).href;
        const shareData = {
            title: title || document.title,
            text: title || '',
            url: shareUrl
        };

        if (isWindows()) {
            await copyText(shareUrl);
            showToast('info', 'Windows 目前沒有可用的系統分享目標，已改為複製連結。');
            return;
        }

        const canNativeShare = typeof navigator.share === 'function'
            && (typeof navigator.canShare !== 'function' || navigator.canShare(shareData));

        if (canNativeShare) {
            await navigator.share(shareData);
            return;
        }

        await copyText(shareUrl);
        showToast('info', '此裝置不支援系統分享，已複製連結。');
    }

    function isOverview() {
        return activeTab === 'overview';
    }

    function renderOverview() {
        overviewHost.innerHTML = overviewTemplate?.innerHTML || '';
        listControls.hidden = true;
        listCard.hidden = true;
        footer.hidden = true;
    }

    function syncRouteState() {
        if (overviewButton) {
            overviewButton.hidden = isOverview();
        }
        if (totalCountBadge) {
            totalCountBadge.hidden = isOverview();
        }

        const url = new URL(window.location.href);
        if (isOverview()) {
            url.searchParams.set('tab', 'overview');
        } else {
            url.searchParams.set('tab', activeTab);
        }
        window.history.replaceState({}, '', `${url.pathname}${url.search}${url.hash}`);
    }

    function renderTabState() {
        syncRouteState();

        if (isOverview()) {
            renderOverview();
            return;
        }

        overviewHost.innerHTML = '';
        listControls.hidden = false;
        listCard.hidden = false;
        if (typeSelect) typeSelect.value = activeTab;
        const state = stateFor(activeTab);
        results.innerHTML = state.html;
        keywordInput.value = state.keyword;
        clearButton.hidden = !state.keyword;
        if (totalCountBadge) totalCountBadge.textContent = `${state.total || 0} 筆`;
        updateFooter(state);
    }

    function updateFooter(state) {
        footer.hidden = !state.loaded;

        if (!state.total) {
            count.textContent = '';
            if (totalCountBadge) totalCountBadge.textContent = '0 筆';
            complete.hidden = true;
            return;
        }

        count.textContent = `已顯示 ${state.shown} / ${state.total} 筆`;
        if (totalCountBadge) totalCountBadge.textContent = `${state.total} 筆`;
        complete.hidden = !state.done;
    }

    async function load(reset = false) {
        if (!activeTab || !endpoints[activeTab]) return;

        let state = stateFor(activeTab);
        if (state.loading || (!reset && state.done)) return;

        if (reset) {
            state = { page: 0, total: 0, shown: 0, keyword: keywordInput.value.trim(), loaded: false, done: false, html: '', loading: false };
        }

        state.loading = true;
        states.set(activeTab, state);
        setBusy(true);

        controller?.abort();
        controller = new AbortController();

        try {
            const nextPage = state.page + 1;
            const url = new URL(endpoints[activeTab], window.location.origin);
            url.searchParams.set('page', nextPage.toString());
            if (state.keyword) {
                url.searchParams.set('keyword', state.keyword);
            }

            const response = await fetch(url, {
                credentials: 'same-origin',
                cache: 'no-store',
                headers: { 'X-Requested-With': 'XMLHttpRequest' },
                signal: controller.signal
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }

            const html = await response.text();
            const temp = document.createElement('div');
            temp.innerHTML = html;

            const meta = temp.querySelector('[data-iso-page-meta]');
            const items = [...temp.querySelectorAll('[data-iso-item]')];
            const total = Number(meta?.dataset.total || 0);
            meta?.remove();

            state.page = nextPage;
            state.total = total;
            state.shown += items.length;
            state.loaded = true;
            state.done = state.shown >= total || items.length === 0;
            state.html += temp.innerHTML;
            state.loading = false;
            states.set(activeTab, state);

            results.innerHTML = state.html || '<div class="px-7 py-12 text-center text-secondary-foreground">目前沒有符合條件的資料。</div>';
            updateFooter(state);
        } catch (error) {
            if (error.name !== 'AbortError') {
                results.innerHTML = '<div class="px-7 py-12 text-center text-danger">資料載入失敗，請稍後再試。</div>';
            }
            state.loading = false;
            states.set(activeTab, state);
        } finally {
            setBusy(false);
        }
    }

    typeSelect?.addEventListener('change', async () => {
        if (!isOverview()) {
            const current = stateFor(activeTab);
            current.html = results.innerHTML;
            states.set(activeTab, current);
        }
        activeTab = typeSelect.value;
        renderTabState();
        if (!stateFor(activeTab).loaded) {
            await load(true);
        }
    });

    root.addEventListener('click', async event => {
        const target = event.target.closest('[data-iso-overview-target]');
        if (!target) return;

        const targetTab = target.dataset.isoOverviewTarget;
        if (!endpoints[targetTab]) return;
        activeTab = targetTab;
        if (typeSelect) typeSelect.value = targetTab;
        renderTabState();
        if (!stateFor(activeTab).loaded) {
            await load(true);
        }
    });

    form.addEventListener('submit', async event => {
        event.preventDefault();
        await load(true);
        clearButton.hidden = !keywordInput.value.trim();
    });

    clearButton.addEventListener('click', async () => {
        keywordInput.value = '';
        clearButton.hidden = true;
        await load(true);
    });

    document.addEventListener('click', async event => {
        const shareButton = event.target.closest('[data-iso-share-link="true"]');
        if (shareButton) {
            event.preventDefault();
            try {
                await shareLink(shareButton.dataset.shareTitle, shareButton.dataset.shareUrl);
            } catch (error) {
                if (error?.name === 'AbortError') {
                    return;
                }
                try {
                    await copyText(new URL(shareButton.dataset.shareUrl || window.location.href, window.location.origin).href);
                    showToast('info', '無法開啟系統分享，已改為複製連結。');
                } catch {
                    showToast('destructive', '無法分享或複製文件連結，請稍後再試。');
                }
            }
            return;
        }

        const copyButton = event.target.closest('[data-iso-copy-link="true"]');
        if (copyButton) {
            event.preventDefault();
            try {
                await copyText(new URL(copyButton.dataset.copyUrl || window.location.href, window.location.origin).href);
                showToast('info', '文件連結已複製。');
            } catch {
                showToast('destructive', '無法複製文件連結，請稍後再試。');
            }
        }
    });

    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) {
            load(false);
        }
    }, { rootMargin: '240px 0px' });

    observer.observe(sentinel);

    renderTabState();
    if (!isOverview()) {
        load(true);
    }
})();
