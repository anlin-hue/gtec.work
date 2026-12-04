(() => {
    const lookup = document.getElementById('pwa-stock-lookup');
    if (!lookup) return;

    const form = document.getElementById('pwa-stock-search');
    const root = form?.getAttribute('action') || '/Pwa/StockLookup';
    const materialsOnly = lookup.dataset.materialsOnly === 'true';
    const positionRows = lookup.dataset.positionRows;
    const scroller = document.getElementById('content');
    const quantities = new Intl.NumberFormat(document.documentElement.lang || 'zh-TW', { maximumFractionDigits: 4 });
    const keyword = form?.elements.namedItem('q');
    const warehouse = form?.elements.namedItem('warehouseId');
    const kindFilters = Array.from(form?.querySelectorAll('[data-stock-kind-filter]') || []);
    const results = document.getElementById('pwa-stock-results');
    const sentinel = document.getElementById('pwa-stock-sentinel');
    const retry = document.getElementById('pwa-stock-retry');
    const template = document.getElementById('pwa-stock-result-template');
    const inputStatus = document.getElementById('pwa-stock-input-status');
    const labels = { Product: '物料', Item: '品項', Layer: '儲位', Bin: '箱子' };
    let query;
    let submitTimer;
    let scanLookup;

    function selectedWarehouse() {
        const value = warehouse?.value ?? lookup.dataset.warehouseId;
        return value === 'all' ? '' : (value || '');
    }

    function params(q, warehouseId) {
        const values = new URLSearchParams();
        if (q) values.set('q', q);
        if (warehouseId) values.set('warehouseId', warehouseId);
        return values;
    }

    function detailUrl(row, warehouseId) {
        if (row.kind === 'Product') {
            const from = new URLSearchParams({ returnUrl: location.pathname + location.search });
            if (row.matchedSkuId) from.set('matchedSkuId', row.matchedSkuId);
            return '/Pwa/Materials/Product/' + row.id + '?' + from;
        }
        const scope = params('', warehouseId);
        if (row.kind === 'Item' && !materialsOnly) scope.set('warehouse', 'true');
        const path = row.kind === 'Item' ? '/Pwa/Materials/Item/' : '/Pwa/StockLookup/' + row.kind + '/';
        return path + row.id + (scope.size ? '?' + scope : '');
    }

    function render(row, context) {
        const type = labels[row.kind];
        if (!type || (materialsOnly && row.kind !== 'Product')) return;
        const key = row.kind + ':' + row.id;
        if (context.seen.has(key)) return;
        context.seen.add(key);
        const fragment = template.content.cloneNode(true);
        const link = fragment.querySelector('a');
        link.href = detailUrl(row, context.warehouseId);
        const frame = fragment.querySelector('[data-material-photo]');
        frame.hidden = !['Item', 'Product'].includes(row.kind);
        if (row.kind === 'Product') {
            window.GTecPwaMaterialPhoto.show(frame, row.productPhotoId && '/Product/Products/Media/' + row.productPhotoId);
            const count = fragment.querySelector('[data-stock-quantity]');
            count.textContent = row.skuCount + ' 個規格品項';
            count.hidden = false;
        }
        if (row.kind === 'Item' && row.mainPhotoId && row.warehousePhotoScopeId) {
            window.GTecPwaMaterialPhoto.show(frame,
                '/Pwa/Materials/WarehousePhoto/' + row.warehousePhotoScopeId + '/' + row.id + '/' + row.mainPhotoId);
        }
        fragment.querySelector('[data-stock-name]').textContent = row.name || row.code;
        fragment.querySelector('[data-stock-kind]').textContent = type;
        fragment.querySelector('[data-stock-summary]').textContent = [row.code, row.summary].filter(Boolean).join(' · ');
        if (row.kind === 'Item') {
            const quantity = fragment.querySelector('[data-stock-quantity]');
            quantity.textContent = row.quantity == null ? '無庫存查閱權限'
                : (row.quantity === 0 ? '零庫存' : '有庫存') + ' · ' + quantities.format(row.quantity) + ' ' + (row.unit || '');
            quantity.hidden = false;
        }
        results.append(fragment);
    }

    const observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) load(query);
    }, { root: scroller, rootMargin: '0px 0px 160px 0px' });

    async function load(context) {
        if (!context || context !== query || context.loading || !context.more) return;
        context.loading = true;
        observer.unobserve(sentinel);
        retry.hidden = true;
        results.setAttribute('aria-busy', 'true');
        sentinel.textContent = '載入中…';
        const values = params(context.q, context.warehouseId);
        for (const [kind, enabled] of context.kinds) values.set(kind, enabled);
        values.set('page', context.page);
        try {
            const response = await fetch((positionRows || root + '/UnifiedRows') + '?' + values, {
                signal: context.abort.signal, headers: { Accept: 'application/json' }
            });
            if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error();
            const data = await response.json();
            if (context !== query) return;
            context.rows.push(...data.items);
            data.items.forEach(row => render(row, context));
            context.page++;
            context.more = data.hasMore;
            sentinel.textContent = context.more ? '' : context.seen.size ? '已顯示全部結果' : (positionRows ? '此位置目前沒有物料。' : materialsOnly ? '找不到符合條件的物料。' : '找不到符合條件的品項、儲位或箱子。');
            if (context.restore && context.more && context.page <= context.restore.pages) {
                context.loading = false;
                await load(context);
                return;
            }
            if (context.restore) {
                scroller.scrollTop = context.restore.top;
                context.restore = null;
            }
            if (context.more) observer.observe(sentinel);
        } catch (error) {
            if (context !== query || error.name === 'AbortError') return;
            sentinel.textContent = '無法載入庫存查詢結果，請重試。';
            retry.hidden = false;
        } finally {
            context.loading = false;
            if (context === query) results.setAttribute('aria-busy', 'false');
        }
    }

    function updateSearchUrl(context) {
        const url = new URL(location.href);
        const values = params(context.q, context.warehouseId);
        for (const [kind, enabled] of context.kinds) {
            if (!enabled) values.set(kind, 'false');
        }
        url.search = values.toString();
        history.replaceState(history.state, '', url);
        document.querySelectorAll('#pwa-tour-bottom-nav a').forEach(link => {
            const destination = new URL(link.href);
            if (materialsOnly || !destination.pathname.startsWith(root) || destination.pathname === '/Pwa/Materials/Cart') return;
            destination.search = params('', context.warehouseId).toString();
            link.href = destination.href;
        });
    }

    function rememberList() {
        if (!query) return;
        const state = { pages: query.page - 1, top: scroller.scrollTop };
        history.replaceState({ ...history.state, lookup: state }, '');
        if (!materialsOnly || !lookup.dataset.listUser || !state.pages) return;
        try {
            sessionStorage.setItem('gtec-material-search:product:' + lookup.dataset.listUser, JSON.stringify({
                url: location.pathname + location.search, top: state.top, rows: query.rows, page: query.page, more: query.more
            }));
        } catch { /* Restore may fall back to loading the first page. */ }
    }

    function search(value, restore = null, useCachedList = false) {
        clearTimeout(submitTimer);
        scanLookup?.abort();
        query?.abort.abort();
        observer.unobserve(sentinel);
        query = {
            q: value.trim(), warehouseId: selectedWarehouse(),
            kinds: kindFilters.map(input => [input.dataset.stockKindFilter, input.checked && !input.disabled]),
            page: 1, restore, more: true, loading: false, rows: [], seen: new Set(), abort: new AbortController()
        };
        results.replaceChildren();
        if (!restore && !positionRows) history.replaceState({ ...history.state, lookup: null }, '');
        if (!positionRows) updateSearchUrl(query);
        if (useCachedList && materialsOnly) {
            try {
                const cached = JSON.parse(sessionStorage.getItem('gtec-material-search:product:' + lookup.dataset.listUser));
                if (cached?.url === location.pathname + location.search && Array.isArray(cached.rows)) {
                    query.rows = cached.rows.filter(row => row.kind === 'Product');
                    query.rows.forEach(row => render(row, query));
                    query.page = cached.page;
                    query.more = cached.more;
                    query.restore = null;
                    sentinel.textContent = query.more ? '' : '已顯示全部結果';
                    requestAnimationFrame(() => { scroller.scrollTop = cached.top; });
                    if (query.more) observer.observe(sentinel);
                    return;
                }
            } catch { /* A missing cache does not block search. */ }
        }
        if (!restore) scroller.scrollTop = 0;
        load(query);
    }

    results.addEventListener('click', event => {
        if (!event.target.closest('a') || !query) return;
        if (keyword && keyword.value.trim() !== query.q) { event.preventDefault(); return; }
        rememberList();
    });
    retry.addEventListener('click', () => load(query));
    if (!form) {
        search('', history.state?.lookup);
        return;
    }

    const camera = document.getElementById('pwa-stock-camera');
    const video = document.getElementById('pwa-stock-video');
    const speechButton = document.getElementById('pwa-stock-speech');
    let cameraControls;
    let cameraToken = 0;
    let recognition;

    function closeCamera() {
        cameraToken++;
        cameraControls?.stop();
        cameraControls = null;
        video.srcObject?.getTracks().forEach(track => track.stop());
        camera.hidden = true;
    }

    async function scanPosition(code) {
        clearTimeout(submitTimer);
        query?.abort.abort();
        query = null;
        observer.unobserve(sentinel);
        results.replaceChildren();
        retry.hidden = true;
        results.setAttribute('aria-busy', 'false');
        sentinel.textContent = '正在查詢儲位或箱號…';
        scanLookup?.abort();
        const active = scanLookup = new AbortController();
        try {
            if (lookup.dataset.readPositions === 'true') {
                const response = await fetch('/Pwa/StockLookup/ResolveScan?' + new URLSearchParams({ code }),
                    { signal: active.signal, headers: { Accept: 'application/json' } });
                if (active.signal.aborted) return;
                if (response.ok && response.headers.get('content-type')?.includes('application/json')) {
                    const target = await response.json();
                    if (active.signal.aborted) return;
                    if (target && ['Layer', 'Bin'].includes(target.kind) && Number.isInteger(target.id) && target.id > 0) {
                        location.assign('/Pwa/StockLookup/' + target.kind + '/' + target.id);
                        return;
                    }
                } else if (response.status !== 204 && response.status !== 403 && !response.redirected) {
                    throw new Error();
                }
            }
            sentinel.textContent = '找不到符合掃描內容的儲位或箱子。';
        } catch {
            if (!active.signal.aborted) sentinel.textContent = '無法查詢掃描內容，請重新掃描。';
        }
    }

    async function openCamera() {
        closeCamera();
        const token = cameraToken;
        camera.hidden = false;
        inputStatus.textContent = '';
        camera.scrollIntoView({ block: 'nearest' });
        let busy = false;
        try {
            const controls = await window.GTecStockLookupScanner.start(video.id, code => {
                const normalized = code.normalize('NFKC').trim().slice(0, keyword.maxLength);
                if (!normalized || busy || token !== cameraToken) return;
                busy = true;
                closeCamera();
                keyword.value = normalized;
                if (materialsOnly) void scanPosition(normalized);
                else search(normalized);
            });
            if (token === cameraToken) cameraControls = controls;
            else controls.stop();
        } catch {
            if (token !== cameraToken) return;
            closeCamera();
            inputStatus.textContent = '無法使用相機或未取得授權，請手動輸入。';
            keyword.focus();
        }
    }

    const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    if (!Recognition) {
        speechButton.disabled = true;
        speechButton.title = '此瀏覽器不支援語音輸入';
    } else {
        speechButton.addEventListener('click', () => {
            if (recognition) return;
            try {
                const active = new Recognition();
                active.lang = 'zh-TW';
                active.onresult = event => {
                    keyword.value = event.results[0][0].transcript.slice(0, keyword.maxLength);
                    inputStatus.textContent = '已填入辨識文字，請確認後搜尋。';
                };
                active.onerror = () => { inputStatus.textContent = '語音辨識未完成，仍可手動輸入。'; };
                active.onend = () => {
                    recognition = null;
                    speechButton.disabled = false;
                };
                recognition = active;
                speechButton.disabled = true;
                active.start();
                inputStatus.textContent = '正在聆聽…';
            } catch {
                recognition = null;
                speechButton.disabled = false;
                inputStatus.textContent = '無法啟動語音辨識，請手動輸入。';
            }
        });
    }

    let composing = false;
    let imeEnter = false;
    keyword.addEventListener('compositionstart', () => { composing = true; });
    function queueSearch() {
        clearTimeout(submitTimer);
        scanLookup?.abort();
        const value = keyword.value.trim();
        if (value === query?.q && !query?.abort.signal.aborted) return;
        query?.abort.abort();
        submitTimer = setTimeout(() => search(value), 300);
    }
    keyword.addEventListener('compositionend', () => { composing = false; queueSearch(); });
    keyword.addEventListener('input', event => {
        if (!composing && !event.isComposing) queueSearch();
    });
    keyword.addEventListener('keydown', event => {
        if (event.key !== 'Enter' || !(composing || event.isComposing || event.keyCode === 229)) return;
        imeEnter = true;
        setTimeout(() => { imeEnter = false; }, 0);
    });
    form.addEventListener('submit', event => {
        event.preventDefault();
        if (composing || imeEnter) return;
        inputStatus.textContent = '';
        closeCamera();
        search(keyword.value);
    });
    warehouse?.addEventListener('change', () => {
        if (query?.warehouseId === selectedWarehouse()) return;
        closeCamera();
        search(keyword.value);
    });
    kindFilters.forEach(input => input.addEventListener('change', () => search(keyword.value)));
    document.getElementById('pwa-stock-scan').addEventListener('click', openCamera);
    document.getElementById('pwa-stock-camera-close').addEventListener('click', closeCamera);
    document.addEventListener('visibilitychange', () => { if (document.hidden) closeCamera(); });
    window.addEventListener('pagehide', () => {
        clearTimeout(submitTimer);
        scanLookup?.abort();
        closeCamera();
        recognition?.abort();
    });

    const initialUrl = new URLSearchParams(location.search);
    kindFilters.forEach(input => {
        if (!input.disabled) input.checked = initialUrl.get(input.dataset.stockKindFilter) !== 'false';
    });
    const autoScan = !materialsOnly && initialUrl.get('scan') === '1';
    keyword.value = initialUrl.get('q') ?? initialUrl.get('keyword') ?? '';
    search(keyword.value, history.state?.lookup, true);
    if (autoScan) openCamera();
})();
