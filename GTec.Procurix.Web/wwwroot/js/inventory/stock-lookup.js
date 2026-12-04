(() => {
    'use strict';
    const bootNode = document.getElementById('stock-boot');
    if (!bootNode) return;
    const { model: m, texts: t, statuses, binStatuses, sourceTypes } = JSON.parse(bootNode.textContent);
    const root = document.getElementById('stock-lookup');
    const results = document.getElementById('stock-results');
    const form = document.getElementById('stock-filter');
    const message = document.getElementById('stock-message');
    const storageKey = 'gtec.stock.recent.' + m.userKey;
    const continuousKey = 'gtec.stock.continuous.' + m.userKey;
    let restoredPages = new URLSearchParams(location.search);
    let generation = 0, controls, cameraRequest = 0, resolving = false;
    const sections = new Map();
    const text = (k) => t[k] || k;
    const stateText = (s) => statuses[s] || s;
    const stamp = (s) => {
        if (!s) return '—';
        const iso = /Z$|[+-]\d\d:\d\d$/.test(s) ? s : s + 'Z';
        const date = new Date(iso);
        return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString();
    };
    const el = (tag, cls, value) => {
        const node = document.createElement(tag);
        if (cls) node.className = cls;
        if (value !== undefined && value !== null) node.textContent = String(value);
        return node;
    };
    const link = (label, url, cls = 'text-primary hover:underline') => {
        const node = el('a', cls, label); node.href = url; return node;
    };
    const detailUrl = (kind, id) => m.baseUrl + '/' + kind + '/' + Number(id);
    const badge = (value) => el('span', 'kt-badge kt-badge-sm kt-badge-outline', value);
        const makeWarningList = (values) => {
        const box = el('div', 'grid gap-2');
        (values || []).forEach(v => box.appendChild(el('div', 'kt-alert kt-alert-warning', text(v)))); return box;
    };
    const getSaved = (key, fallback) => { try { return JSON.parse(localStorage.getItem(key) || 'null') ?? fallback; } catch { return fallback; } };
    const setSaved = (key, value) => { try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* private browser or storage unavailable */ } };
    function recentRows() {
        const rows = getSaved(storageKey, []);
        return Array.isArray(rows) ? rows.filter(x => ['Item', 'Layer', 'Bin'].includes(x.kind) && Number.isSafeInteger(x.id) && x.id > 0).slice(0, 20) : [];
    }
    function remember(kind, id, code, name) {
        if (!m.mobile) return;
        setSaved(storageKey, [{ kind, id: Number(id), code, name }, ...recentRows().filter(x => !(x.kind === kind && x.id === Number(id)))].slice(0, 20));
    }
    function renderRecents() {
        const list = document.getElementById('stock-recent-list'); if (!list) return;
        list.replaceChildren(); const rows = recentRows();
        if (!rows.length) list.appendChild(el('p', 'text-sm text-secondary-foreground', text('EmptyRecent')));
        rows.forEach(row => list.appendChild(card({ ...row, totals: [], warnings: [] })));
    }
    function card(row) {
        const kind = row.kind || 'Item';
        const tone = kind === 'Item' ? 'bg-muted/60' : kind === 'Layer' ? 'bg-primary/5' : 'bg-accent/60';
        const article = el('article', 'kt-card min-w-0 overflow-visible ' + tone);
        const body = link('', detailUrl(kind, row.id), 'kt-card-content p-5 block min-w-0');
        const top = el('div', 'flex items-start gap-3');
        const icon = el('i', 'ki-filled ' + (kind === 'Item' ? 'ki-package' : kind === 'Layer' ? 'ki-geolocation' : 'ki-box') + ' text-xl text-primary');
        const info = el('div', 'grid gap-2 min-w-0 grow');
        info.append(badge(text(kind)), el('h3', 'text-base font-semibold text-mono break-words', row.name || row.code), el('div', 'text-sm break-all', row.code));
        if (row.specification) info.appendChild(el('div', 'text-sm text-secondary-foreground', row.specification));
        if (row.status) info.appendChild(badge(binStatuses[row.status] || row.status));
        (row.totals || []).forEach(total => info.appendChild(el('div', 'text-sm font-medium', stateText(total.status) + ': ' + total.quantity + ' ' + total.unit)));
        if (row.positionCount !== undefined && kind === 'Item') info.appendChild(el('div', 'text-xs text-secondary-foreground', row.positionCount + ' ' + text('Positions')));
        if (row.itemCount !== undefined && (kind === 'Bin' || kind === 'Layer')) info.appendChild(el('div', 'text-xs text-secondary-foreground', row.itemCount + ' ' + text('ItemCount')));
        top.append(icon, info, el('i', 'ki-filled ki-right ms-auto')); body.appendChild(top); article.appendChild(body);
        if (row.warnings?.length) article.appendChild(makeWarningList(row.warnings));
        return article;
    }
    function stockCard(row) {
        const article = card({ kind: 'Item', id: row.skuId, code: row.skuCode, name: row.name, specification: row.specification,
            totals: [{ status: row.status, unit: row.unit, quantity: row.quantity }], warnings: row.warnings });
        const links = el('div', 'px-5 pb-5 flex flex-wrap gap-3 text-sm');
        if (row.warehouseName) links.appendChild(el('span', 'text-secondary-foreground', row.warehouseName));
        if (row.locationCode) links.appendChild(link(row.locationCode, detailUrl('Layer', row.locationId)));
        if (row.binId && row.binCode) links.appendChild(link(row.binCode, detailUrl('Bin', row.binId)));
        else links.appendChild(badge(text('Loose')));
        links.appendChild(el('time', 'text-xs text-secondary-foreground', stamp(row.lastStockAt))); article.appendChild(links);
        return article;
    }
    function traceLinks(row) {
        const box = el('div', 'flex flex-wrap gap-2 text-sm');
        const allowed = row.captureSource ? m.canCaptureTrace : m.canOpeningTrace;
        if (row.itemId && allowed) {
            const route = row.captureSource ? '/Inventory/FormalReceive/Trace?itemId=' : '/Inventory/OpeningBalances/Trace?itemId=';
            box.appendChild(link(text('Trace'), route + row.itemId));
        } else if (row.itemId) box.appendChild(el('span', 'text-xs text-secondary-foreground', text('SourceRestricted')));
        return box;
    }
    function historyCard(row, section) {
        const article = el('article', 'kt-card'); const body = el('div', 'kt-card-content p-5 grid gap-2');
        body.appendChild(el('h3', 'font-medium', '#' + row.id));
        body.appendChild(el('time', 'text-sm text-secondary-foreground', stamp(row.occurredAt || row.movedAt)));
        if (section === 'Movements') {
            body.appendChild(el('div', 'break-words', (row.fromLocation || text('Unassigned')) + ' → ' + (row.toLocation || text('Unassigned'))));
            body.appendChild(el('div', 'text-sm', row.reason));
        } else {
            body.append(badge(row.type), badge(stateText(row.status)), el('div', 'font-medium', row.quantity + ' ' + row.unit));
            body.appendChild(el('div', 'text-sm', text('Lot') + ': ' + (row.lotCode || '—') + ' · ' + text('Batch') + ': ' + (row.batchCode || '—')));
            body.appendChild(el('div', 'text-sm', text('Source') + ': ' + (sourceTypes[row.sourceType] || row.sourceType || '—') + ' / ' + (row.sourceReference || '—')));
            if (row.locationCode) body.appendChild(link(row.locationCode, detailUrl('Layer', row.locationId)));
            if (row.binCode) body.appendChild(link(row.binCode, detailUrl('Bin', row.binId)));
            body.appendChild(traceLinks(row));
        }
        article.appendChild(body); return article;
    }
    function desktopRows(section, rows, append, container) {
        let table = container.querySelector('table');
        if (!table || !append) {
            container.replaceChildren(); const scroll = el('div', 'kt-scrollable-x-auto gtec-datatable-scroll');
            table = el('table', 'kt-table kt-table-border min-w-[900px]'); const head = el('thead'); const tr = el('tr');
            const labels = section === 'Stock' || section === 'Loose' ? ['Item', 'Specification', 'Quantity', 'Status', 'Location', 'Bin', 'Updated'] :
                section === 'Transactions' ? ['Code', 'Date', 'Quantity', 'Status', 'Source', 'Lot', 'Batch'] :
                section === 'Movements' ? ['Date', 'From', 'To', 'Reason'] : ['Code', 'Name', 'Specification', 'Stock'];
            labels.forEach(k => tr.appendChild(el('th', '', text(k)))); head.appendChild(tr); table.append(head, el('tbody')); scroll.appendChild(table); container.appendChild(scroll);
        }
        const body = table.querySelector('tbody');
        rows.forEach(row => {
            const tr = el('tr');
            const cell = (value) => { const td = el('td'); if (value instanceof Node) td.appendChild(value); else td.textContent = value ?? '—'; tr.appendChild(td); };
            if (section === 'Stock' || section === 'Loose') {
                cell(link(row.name + ' / ' + row.skuCode, detailUrl('Item', row.skuId))); cell(row.specification); cell(row.quantity + ' ' + row.unit); cell(badge(stateText(row.status)));
                cell(row.locationCode ? link(row.locationCode, detailUrl('Layer', row.locationId)) : '—'); cell(row.binCode ? link(row.binCode, detailUrl('Bin', row.binId)) : text('Loose'));
                const time = el('div', '', stamp(row.lastStockAt)); time.appendChild(makeWarningList(row.warnings)); cell(time);
            } else if (section === 'Transactions') {
                const name = el('div', '', '#' + row.id + ' / ' + row.type); name.appendChild(traceLinks(row)); cell(name); cell(stamp(row.occurredAt)); cell(row.quantity + ' ' + row.unit); cell(stateText(row.status)); cell((sourceTypes[row.sourceType] || row.sourceType || '—') + ' / ' + (row.sourceReference || '—')); cell(row.lotCode); cell(row.batchCode);
            } else if (section === 'Movements') { cell(stamp(row.movedAt)); cell(row.fromLocation || text('Unassigned')); cell(row.toLocation || text('Unassigned')); cell(row.reason); }
            else {
                cell(link(row.code, detailUrl(row.kind, row.id))); cell(row.name); cell(row.specification);
                const total = el('div', 'grid gap-2'); if (row.status) total.appendChild(badge(binStatuses[row.status] || row.status));
                row.totals.forEach(x => total.appendChild(el('div', '', stateText(x.status) + ': ' + x.quantity + ' ' + x.unit)));
                total.appendChild(makeWarningList(row.warnings)); cell(total);
            }
            body.appendChild(tr);
        });
    }
    function filterParams() {
        const params = new URLSearchParams();
        if (form) new FormData(form).forEach((value, key) => { if (String(value)) params.set(key, String(value)); });
        if (m.mobile) params.set('PageSize', '20');
        return params;
    }
    async function resolve(code) {
        const url = new URL(m.baseUrl + '/Resolve', location.origin); url.searchParams.set('code', code);
        const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store' });
        if (!response.ok || response.redirected) throw new Error(); return response.json();
    }
    function createSection(section, lazy = false) {
        const node = el('section', 'kt-card min-w-0'); const header = el('div', 'kt-card-header');
        const label = el('h2', 'kt-card-title', text(section)); const count = badge(''); header.append(label, count);
        const items = el('div', m.mobile ? 'kt-card-content p-5 grid gap-4' : 'kt-card-table gtec-datatable-scope min-w-0');
        const footer = el('div', 'kt-card-footer flex flex-wrap justify-between gap-3');
        const status = el('span', 'text-sm text-secondary-foreground'); footer.appendChild(status);
        const sentinel = el('div', 'h-1'); const retry = el('button', 'kt-btn kt-btn-outline kt-btn-sm', text('Retry')); retry.type = 'button'; retry.hidden = true;
        footer.appendChild(retry); node.append(header, items, footer, sentinel); results.appendChild(node);
        const state = { section, node, items, footer, status, count, sentinel, retry, page: 0, more: true, busy: false, loaded: false, gen: generation, lazy };
        sections.set(section, state); retry.addEventListener('click', () => load(state, state.failedPage || state.page + 1));
        if (lazy) {
            const button = el('button', 'kt-btn kt-btn-outline', text(section)); button.type = 'button'; items.appendChild(button);
            button.addEventListener('click', () => { state.lazy = false; load(state, 1); }, { once: true });
        } else {
            const saved = Number(restoredPages.get("page" + section));
            load(state, !m.mobile && Number.isSafeInteger(saved) && saved > 1 ? saved : 1);
        }
        return state;
    }
    function rememberPages() {
        if (m.mobile) return;
        const url = new URL(location.href);
        sections.forEach(s => { if (s.loaded) url.searchParams.set('page' + s.section, String(s.page)); });
        history.replaceState(null, '', url);
    }
    async function load(s, page) {
        if (s.busy || s.gen !== generation) return;
        s.busy = true; s.failedPage = page; s.retry.hidden = true; s.status.textContent = text('Loading');
        try {
            const params = filterParams(); params.set('kind', m.kind); params.set('section', s.section); params.set('Page', String(page));
            if (m.id) params.set('id', String(m.id));
            const response = await fetch(m.baseUrl + '/Rows?' + params, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok || response.redirected) throw new Error();
            const data = await response.json(); if (s.gen !== generation) return;
            const append = m.mobile && page > 1; if (!append) s.items.replaceChildren();
            s.failedPage = null; s.page = data.page; s.more = data.hasMore; s.loaded = true; s.count.textContent = data.totalCount + ' ' + text('ResultCount');
            if (!data.items.length && !append) s.items.appendChild(el('p', 'p-5 text-sm text-secondary-foreground', ['Stock', 'Loose'].includes(s.section) ? text('NoStock') : text('Empty')));
            if (m.mobile) data.items.forEach(row => s.items.appendChild(['Stock', 'Loose'].includes(s.section) ? stockCard(row) : ['Movements', 'Transactions'].includes(s.section) ? historyCard(row, s.section) : card(row)));
            else if (data.items.length) desktopRows(s.section, data.items, false, s.items);
            // Search categories are shown only when they have results.
            s.node.hidden = m.kind === 'Search' && data.totalCount === 0;
            s.footer.querySelectorAll('[data-stock-page]').forEach(x => x.remove());
            s.status.textContent = m.mobile ? '' : text('PageInfo').replace('{0}', data.page).replace('{1}', Math.max(1, Math.ceil(data.totalCount / data.pageSize))).replace('{2}', data.totalCount);
            if (!m.mobile) {
                [[text('Previous'), data.page - 1, data.page > 1], [text('Next'), data.page + 1, data.hasMore]].forEach(([label, value, enabled]) => {
                    const button = el('button', 'kt-btn kt-btn-outline kt-btn-sm', label); button.type = 'button'; button.disabled = !enabled;
                    button.dataset.stockPage = String(value); button.addEventListener('click', () => load(s, value)); s.footer.appendChild(button);
                }); rememberPages();
            } else if (s.more && !s.observer) {
                s.observer = new IntersectionObserver(entries => { if (entries.some(x => x.isIntersecting) && s.more && !s.busy && s.retry.hidden) load(s, s.page + 1); }, { root: document.getElementById('content'), rootMargin: '300px 0px' });
                s.observer.observe(s.sentinel);
            }
            if (m.kind === 'Search' && [...sections.values()].every(x => x.loaded)) {
                const empty = [...sections.values()].every(x => x.node.hidden);
                message.textContent = empty ? text('NoItems') : '';
            }
        } catch {
            if (s.gen !== generation) return; s.node.hidden = false; s.status.textContent = text('Error'); s.retry.hidden = false;
        } finally {
            s.busy = false;
            // If a short result batch leaves its sentinel visible, advance one batch.
            if (m.mobile && s.more && s.loaded && s.retry.hidden && s.gen === generation) {
                const box = s.sentinel.getBoundingClientRect(); const viewport = document.getElementById('content')?.getBoundingClientRect();
                if (box.top < (viewport?.bottom ?? innerHeight) + 300) requestAnimationFrame(() => load(s, s.page + 1));
            }
        }
    }
    function start() {
        restoredPages = new URLSearchParams(location.search);
        generation++; sections.forEach(s => s.observer?.disconnect()); sections.clear(); results.replaceChildren(); message.textContent = '';
        if (m.kind === 'Recent') return;
        if (m.kind === 'Search') {
            if (m.mobile && !filterParams().get('Q') && !filterParams().get('WarehouseId') && !filterParams().get('ZoneId') && !filterParams().get('Storage') && !filterParams().get('IncludeZero')) return;
            ['Item', 'Layer', 'Bin'].forEach(k => createSection(k));
        } else if (m.kind === 'Layer') { createSection('Loose'); createSection('Bin'); }
        else { createSection('Stock'); }
        if (m.kind === 'Item' || m.kind === 'Bin') createSection('Transactions', true);
        if (m.kind === 'Bin') createSection('Movements', true);

    }
    if (form) {
        form.addEventListener('submit', async event => {
            event.preventDefault(); if (resolving) return; resolving = true;
            try {
                const q = filterParams().get('Q') || '';
                const target = q ? await resolve(q) : null;
                if (target) { location.assign(detailUrl(target.kind, target.id)); return; }
                const exactBin = /^BIN-/i.test(q);
                const exactLocation = m.options.warehouses.some(w => q.toUpperCase().startsWith(w.code.toUpperCase() + '-') && q.slice(w.code.length + 1).split('-').length === 3);
                if (exactBin || exactLocation) { message.textContent = text(exactBin ? 'NoBin' : 'NoLocation'); return; }
                // New text search from a detail opens the common search home.
                if (m.kind !== 'Search' && q) { location.assign(m.baseUrl + '?' + filterParams()); return; }
                const url = new URL(location.href); url.search = filterParams().toString(); history.replaceState(null, '', url); start();
            } catch { message.textContent = text('Error'); } finally { resolving = false; }
        });
        const wh = form.elements.namedItem('WarehouseId'); const zone = form.elements.namedItem('ZoneId');
        const zones = () => {
            [...zone.options].forEach(option => { option.hidden = !!wh.value && !!option.dataset.warehouse && option.dataset.warehouse !== wh.value; });
            if (zone.selectedOptions[0]?.hidden) zone.value = '';
        }; wh.addEventListener('change', zones); zones();
    }
    function stopCamera() { cameraRequest++; controls?.stop(); controls = null; const video = document.getElementById('stock-video'); video?.srcObject?.getTracks?.().forEach(track => track.stop()); }
    async function scan() {
        const section = document.getElementById('stock-scanner'); if (!section) return;
        stopCamera(); const token = cameraRequest; section.hidden = false;
        const recentSection = document.getElementById('stock-recents'); if (recentSection) recentSection.hidden = true;
        section.scrollIntoView({ block: 'start' });
        const continuous = document.getElementById('stock-continuous'); continuous.checked = getSaved(continuousKey, false) === true;
        try {
            let busy = false, lastCode = '', lastScanAt = 0;
            const active = await window.GTecStockLookupScanner.start('stock-video', async (code, ctrl) => {
                if (!code || busy || token !== cameraRequest) return;
                if (code === lastCode && Date.now() - lastScanAt < 2000) return;
                lastCode = code; lastScanAt = Date.now(); busy = true;
                try {
                    const target = await resolve(code);
                    if (token !== cameraRequest) return;
                    if (!target) { message.textContent = code.toUpperCase().startsWith('BIN-') ? text('NoBin') : text('NoLocation'); busy = false; return; }
                    setSaved(continuousKey, continuous.checked); remember(target.kind, target.id, target.code, target.code);
                    ctrl.stop(); location.assign(detailUrl(target.kind, target.id));
                } catch { message.textContent = text('Error'); busy = false; }
            });
            if (token !== cameraRequest) active.stop(); else controls = active;
        } catch { if (token === cameraRequest) { section.hidden = true; if (recentSection) recentSection.hidden = false; message.textContent = text('ScanError'); form?.querySelector('input[type=search]')?.focus(); } }
    }
    root.querySelectorAll('[data-stock-scan]').forEach(x => x.addEventListener('click', scan));
    document.getElementById('stock-close-scan')?.addEventListener('click', () => { stopCamera(); document.getElementById('stock-scanner').hidden = true; const recent = document.getElementById('stock-recents'); if (recent) recent.hidden = false; });
    document.getElementById('stock-continuous')?.addEventListener('change', event => setSaved(continuousKey, event.target.checked));
    document.getElementById('stock-clear-recent')?.addEventListener('click', () => { setSaved(storageKey, []); renderRecents(); });
    document.querySelectorAll('[data-stock-time]').forEach(x => { x.textContent = stamp(x.dataset.stockTime); });
    document.addEventListener('visibilitychange', () => { if (document.hidden) stopCamera(); }); window.addEventListener('pagehide', stopCamera);
    const qr = document.getElementById('stock-qr');
    if (qr) try { qr.classList.add('bg-white', 'w-fit'); new ZXingBrowser.BrowserQRCodeSvgWriter().writeToDom(qr, qr.dataset.code, 240, 240); } catch { qr.textContent = text('QrError'); }
    if (m.header) remember(m.kind, m.id, m.header.code, m.header.name);
    renderRecents(); if (document.getElementById('stock-back-scan')) document.getElementById('stock-back-scan').hidden = !getSaved(continuousKey, false);
    start(); if (m.initialAction === 'Scan') scan();
})();
