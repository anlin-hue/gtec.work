// Desktop comprehensive lookup only. Detail and PWA keep stock-lookup.js.
(() => {
    'use strict';
    const boot = document.getElementById('stock-boot');
    if (!boot || boot.dataset.desktopBound === 'true') return;
    const { model: m, texts: t, statuses, binStatuses } = JSON.parse(boot.textContent);
    if (m.mobile || m.kind !== 'Search' || m.initialAction !== 'Search') return;
    const filter = document.getElementById('stock-filter');
    const quick = document.getElementById('stock-quick-search');
    const message = document.getElementById('stock-message');
    boot.dataset.desktopBound = 'true';
    const kinds = ['Item', 'Layer', 'Bin'];
    const states = new Map();
    let generation = 0;
    let currentKind = ({ item: 'Item', location: 'Layer', bin: 'Bin' })[(new URLSearchParams(location.search).get('tab') || '').toLowerCase()] || 'Item';
    const keyword = document.getElementById('stock-keyword');
    const warehouse = filter.elements.namedItem('WarehouseId');
    const zone = filter.elements.namedItem('ZoneId');
    const layer = document.getElementById('stock-layer');
    const suggestions = document.getElementById('stock-suggestions');
    let suggestionRequest, suggestionTimer, layerRequest;
    let suggestionIndex = -1;
    let composing = false;
    let editHistoryOpen = false;
    const tabValue = kind => kind === 'Layer' ? 'location' : kind.toLowerCase();
    let active = new URLSearchParams(location.search);
    const text = key => t[key] || key;
    const node = (tag, cls, value) => {
        const result = document.createElement(tag);
        if (cls) result.className = cls;
        if (value !== undefined && value !== null) result.textContent = String(value);
        return result;
    };
    const detailUrl = (kind, id) => { const url = new URL(m.baseUrl + '/' + kind + '/' + Number(id), location.origin); if (kind === 'Item') { url.searchParams.set('returnUrl', m.baseUrl + '?' + active.toString()); if (active.get('WarehouseId')) url.searchParams.set('warehouseId', active.get('WarehouseId')); } return url.pathname + url.search; };
    const link = (value, kind, id) => {
        const a = node('a', 'text-primary hover:underline', value);
        a.href = detailUrl(kind, id);
        return a;
    };
    const badge = value => node('span', 'kt-badge kt-badge-sm kt-badge-outline', value);
    const pageKey = kind => 'page' + kind;
    const pageNumber = kind => {
        const value = Number(active.get(pageKey(kind)));
        return Number.isSafeInteger(value) && value > 0 ? Math.min(value, 1000000) : 1;
    };
    function formParams(form) {
        const params = new URLSearchParams();
        new FormData(form).forEach((value, key) => params.set(key, String(value)));
        return params;
    }
    function saveUrl(push = false) {
        const url = new URL(m.baseUrl, location.origin);
        url.search = active.toString();
        if (push && url.href !== location.href) history.pushState(null, '', url);
        else history.replaceState(null, '', url);
    }
    function syncForms() {
        for (const name of ['Q', 'WarehouseId', 'ZoneId', 'Storage', 'IncludeZero', 'Sort', 'PageSize', 'tab', 'selectedId', 'BrandId', 'InventoryStatus', 'HasInventory', 'IsActive']) {
            const value = active.get(name) || (name === 'Sort' ? (currentKind === 'Item' ? 'Name' : 'Code') : name === 'PageSize' ? '20' : '');
            for (const form of [filter, quick]) {
                const control = form.elements.namedItem(name);
                if (!control) continue;
                if (control.type === 'checkbox') control.checked = value === 'true';
                else control.value = value;
            }
        }
        document.querySelectorAll('[data-stock-size]').forEach(select => { select.value = active.get('PageSize') || '20'; });
        document.querySelectorAll('[data-stock-tab]').forEach(anchor => {
            const kind = anchor.dataset.stockTab;
            const url = new URL(m.baseUrl, location.origin); url.search = active.toString();
            url.searchParams.set('tab', tabValue(kind));
            url.searchParams.set('Q', kind === currentKind ? active.get('Q') || '' : active.get('q' + kind) || '');
            url.searchParams.set('selectedId', kind === currentKind ? active.get('selectedId') || '' : active.get('selected' + kind) || '');
            anchor.href = url.toString();
        });
        for (const kind of kinds) {
            for (const form of [filter, quick]) form.elements.namedItem(pageKey(kind)).value = String(pageNumber(kind));
        }
    }
    function emptyRow(state) {
        const tr = node('tr');
        const explicitSearch = !!(active.get('Q')?.trim() || active.get('selectedId'));
        const queried = !!(active.get('WarehouseId') || active.get('ZoneId') || active.get('Storage'));
        const td = node('td', 'text-center py-10 text-secondary-foreground', text(!explicitSearch && queried && active.get('IncludeZero') !== 'true' ? 'EmptyFormalStock' : 'Empty'));
        td.colSpan = state.node.querySelectorAll('thead th').length;
        tr.appendChild(td);
        state.body.replaceChildren(tr);
    }
    function stockSummary(row) {
        const box = node('div', 'grid gap-2');
        for (const total of row.totals || []) {
            const line = node('div', 'flex flex-wrap items-center gap-2');
            line.append(badge(statuses[total.status] || total.status), node('span', '', total.quantity + ' ' + total.unit));
            box.appendChild(line);
        }
        if (!box.childNodes.length) {
            // Layer/Bin cards intentionally do not sum quantities across different SKUs.
            // Their empty Totals array alone does not mean there is no formal stock.
            if (row.hasStock) box.appendChild(node('span', '', row.itemCount + ' ' + text('ItemCount')));
            else {
                box.appendChild(node('span', 'text-secondary-foreground', '0'));
                box.appendChild(badge(text('NoStock')));
            }
        }
        else if (!row.hasStock) box.appendChild(badge(text('NoStock')));
        for (const warning of row.warnings || []) box.appendChild(node('div', 'kt-alert kt-alert-warning', text(warning)));
        return box;
    }
    function renderRows(state, rows) {
        if (!rows.length) { emptyRow(state); return; }
        state.body.replaceChildren();
        for (const row of rows) {
            const tr = node('tr');
            const cell = value => {
                const td = node('td');
                if (value instanceof Node) td.appendChild(value);
                else td.textContent = value ?? '—';
                tr.appendChild(td);
            };
            if (state.kind === 'Item') {
                const thumbnail = link('', 'Item', row.id);
                thumbnail.className = 'gtec-item-list-photo flex items-center justify-center rounded-lg border border-border bg-muted';
                thumbnail.setAttribute('aria-label', row.name);
                const placeholder = () => { const icon = node('i', 'ki-filled ki-picture text-secondary-foreground'); icon.setAttribute('aria-hidden', 'true'); thumbnail.replaceChildren(icon); };
                if (row.mainPhotoId) { const image = node('img'); image.src = m.baseUrl + '/Photo/' + row.id + '/' + row.mainPhotoId; image.alt = ''; image.loading = 'lazy'; image.width = 52; image.height = 52; image.addEventListener('error', placeholder, { once: true }); thumbnail.append(image); } else placeholder();
                cell(thumbnail);
                const name = link('', 'Item', row.id);
                name.classList.add('block', 'gtec-stock-item-name');
                name.append(node('span', 'block truncate font-medium', row.name));
                if (row.specification) name.append(node('span', 'block truncate text-xs text-secondary-foreground', row.specification));
                name.title = [row.name, row.specification].filter(Boolean).join(' / ');
                cell(name);
                const code = node('div', 'flex items-center gap-2 whitespace-nowrap'); code.append(link(row.code, 'Item', row.id));
                if (!row.isActive) { const inactive = badge(text('R05.Inactive')); inactive.classList.add('kt-badge-destructive'); code.append(inactive); }
                cell(code);
                const quantity = node('div'); const total = row.totals?.[0]; quantity.append(node('span', '', total ? total.quantity + ' ' + total.unit : '—'));
                for (const warning of row.warnings || []) quantity.append(node('div', 'text-warning text-xs', text(warning)));
                cell(quantity);
                cell(text('R05.LocationsCount').replace('{0}', row.positionCount));
            } else {
                cell(row.code);
                cell(row.name);
                if (state.kind === 'Bin') cell(badge(binStatuses[row.status] || row.status || '—'));
                cell(stockSummary(row));
                cell(row.itemCount);
                if (state.kind === 'Layer') cell(badge(text('Layer')));
            }
            if (state.kind === 'Item') {
                const menu = node('div', 'kt-menu flex justify-center'); menu.dataset.ktMenu = 'true';
                const item = node('div', 'kt-menu-item'); Object.assign(item.dataset, { ktMenuItemOffset: '0, 10px', ktMenuItemOverflow: 'true', ktMenuItemPlacement: 'bottom-end', ktMenuItemToggle: 'dropdown', ktMenuItemTrigger: 'click|lg:click' });
                const toggle = node('button', 'kt-menu-toggle kt-btn kt-btn-sm kt-btn-icon kt-btn-ghost'); toggle.type = 'button'; toggle.setAttribute('aria-label', text('R05.Actions')); toggle.append(node('i', 'ki-filled ki-dots-vertical text-lg'));
                const dropdown = node('div', 'kt-menu-dropdown gtec-row-action-menu kt-menu-default w-full max-w-[175px]'); dropdown.dataset.ktMenuDismiss = 'true';
                const viewEntry = node('div', 'kt-menu-item'); const viewLink = link('', 'Item', row.id); viewLink.className = 'kt-menu-link'; const icon = node('span', 'kt-menu-icon'); const glyph = node('i', 'ki-filled ki-eye'); glyph.setAttribute('aria-hidden', 'true'); icon.append(glyph); viewLink.append(icon, node('span', 'kt-menu-title', text('View'))); viewEntry.append(viewLink); dropdown.append(viewEntry);
                item.append(toggle, dropdown); menu.append(item); cell(menu);
                [...tr.cells].forEach((td, index) => {
                    if (index === 0 || index === 1 || index === 5) { td.classList.add(index === 0 ? 'gtec-datatable-sticky-start' : index === 1 ? 'gtec-datatable-sticky-start-secondary' : 'gtec-datatable-sticky-end'); if (index === 5) { td.classList.add('end-0', 'gtec-datatable-sticky-end', 'gtec-datatable-action-cell'); } }
                });
            } else cell(link(text('View'), state.kind, row.id));
            state.body.appendChild(tr);
        }
    }
    function renderFooter(state, data) {
        const lastPage = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
        const first = data.items.length ? (data.page - 1) * data.pageSize + 1 : 0;
        const last = data.items.length ? Math.min(first + data.items.length - 1, data.totalCount) : 0;
        state.node.querySelector('[data-stock-count]').textContent = text('FooterCount')
            .replace('{0}', data.totalCount).replace('{1}', first).replace('{2}', last);
        const pager = state.node.querySelector('[data-stock-pagination]');
        pager.replaceChildren();
        const add = (label, page, disabled, current = false, aria = label) => {
            const button = node('button', 'kt-datatable-pagination-button' + (current ? ' active' : '') + (disabled ? ' disabled' : ''), label);
            button.type = 'button'; button.disabled = disabled; button.setAttribute('aria-label', aria);
            if (current) button.setAttribute('aria-current', 'page');
            button.addEventListener('click', () => {
                active.set(pageKey(state.kind), String(page));
                syncForms(); saveUrl(true); load(state, page);
            });
            pager.appendChild(button);
        };
        add('←', data.page - 1, data.page <= 1, false, text('Previous'));
        for (let page = Math.max(1, data.page - 2); page <= Math.min(lastPage, data.page + 2); page++) {
            add(String(page), page, page === data.page, page === data.page);
        }
        add('→', data.page + 1, !data.hasMore, false, text('Next'));
    }
    async function load(state, page) {
        state.request?.abort();
        const request = new AbortController();
        state.request = request;
        const token = generation;
        const feedback = state.node.querySelector('[data-stock-feedback]');
        feedback.hidden = true;
        state.node.setAttribute('aria-busy', 'true');
        state.node.querySelector('[data-stock-loading]').hidden = false;
        state.failedPage = page;
        try {
            const params = new URLSearchParams(active);
            kinds.forEach(kind => params.delete(pageKey(kind)));
            kinds.forEach(kind => { params.delete('q' + kind); params.delete('selected' + kind); });
            params.set('kind', 'Search'); params.set('section', state.kind); params.set('Page', String(page));
            const response = await fetch(m.baseUrl + '/DesktopRows?' + params, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (!response.ok || response.redirected) throw new Error();
            const data = await response.json();
            if (token !== generation || state.request !== request) return;
            const lastPage = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
            if (data.totalCount > 0 && data.page > lastPage) {
                // A smaller result set after a page-size change may invalidate this section's page.
                load(state, lastPage); return;
            }
            if (state.kind === 'Bin' && !active.get('selectedId') && data.query) {
                active.set('Q', data.query); active.set('qBin', data.query); syncForms();
            }
            // Keep the active table and footer visible even for zero records.
            active.set(pageKey(state.kind), String(data.page));
            renderRows(state, data.items);
            window.KTMenu?.createInstances();
            renderFooter(state, data);
            state.failedPage = null;
            active.set(pageKey(state.kind), String(data.page));
            for (const form of [filter, quick]) form.elements.namedItem(pageKey(state.kind)).value = String(data.page);
            saveUrl();
        } catch (error) {
            if (error.name === 'AbortError' || token !== generation || state.request !== request) return;
            feedback.querySelector('span').textContent = text('Error');
            feedback.hidden = false;
        } finally {
            if (state.request === request) {
                state.node.setAttribute('aria-busy', 'false');
                state.node.querySelector('[data-stock-loading]').hidden = true;
                state.request = null;
            }
        }
    }
    function refresh() {
        generation++;
        message.hidden = true;
        states.forEach(state => state.request?.abort());
        load(states.get(currentKind), pageNumber(currentKind));
    }
    // Keep the KTUI menu outside the card/table stacking and overflow contexts.
    document.body.appendChild(suggestions);
    if (typeof suggestions.showPopover === 'function') suggestions.setAttribute('popover', 'manual');
    let candidateRows = [];
    function positionSuggestions() {
        if (suggestions.hidden) return;
        const rect = keyword.getBoundingClientRect();
        if (rect.bottom < 0 || rect.top > window.innerHeight) { closeSuggestions(); return; }
        const width = Math.min(Math.max(rect.width, 360), window.innerWidth - 16);
        suggestions.style.width = width + 'px';
        suggestions.style.left = Math.max(8, Math.min(rect.left, window.innerWidth - width - 8)) + 'px';
        suggestions.style.top = (rect.bottom + 4) + 'px';
        suggestions.style.maxHeight = Math.max(80, Math.min(320, window.innerHeight - rect.bottom - 12)) + 'px';
    }
    function closeSuggestions() {
        clearTimeout(suggestionTimer);
        suggestionRequest?.abort();
        suggestionRequest = null;
        if (typeof suggestions.hidePopover === 'function' && suggestions.matches(':popover-open')) suggestions.hidePopover();
        suggestions.hidden = true;
        suggestions.replaceChildren(); candidateRows = [];
        suggestionIndex = -1;
        keyword.setAttribute('aria-expanded', 'false');
        keyword.removeAttribute('aria-activedescendant');
    }
    function forgetSelection() {
        active.delete('selectedId'); active.delete('selected' + currentKind);
        quick.elements.namedItem('selectedId').value = '';
        filter.elements.namedItem('selectedId').value = '';
        layer.value = '';
    }
    // Enter, suggestion, Apply and Clear all use this single search state.
    function executeSearch({ selection = null, fromFilter = false, clear = false } = {}) {
        const params = new URLSearchParams(active);
        if (clear) {
            for (const name of ['Q', 'selectedId', 'WarehouseId', 'ZoneId', 'Storage', 'BrandId', 'InventoryStatus', 'HasInventory', 'IsActive']) params.delete(name);
            for (const kind of kinds) { params.delete('q' + kind); params.delete('selected' + kind); params.set(pageKey(kind), '1'); }
            params.set('IncludeZero', 'false'); params.set('Sort', currentKind === 'Item' ? 'Name' : 'Code');
            keyword.value = ''; layer.value = '';
        } else {
            const values = formParams(filter);
            for (const name of ['WarehouseId', 'ZoneId', 'Storage', 'Sort', 'PageSize', 'BrandId', 'InventoryStatus', 'HasInventory', 'IsActive']) params.set(name, values.get(name) || '');
            params.set('IncludeZero', values.get('IncludeZero') === 'true' ? 'true' : 'false');
            params.set('Q', keyword.value.trim());
            if (selection) {
                params.set('selectedId', String(selection.id));
                params.set('Q', selection.code); keyword.value = selection.code;
            } else if (fromFilter && currentKind === 'Layer' && layer.value) {
                params.set('selectedId', layer.value);
                params.set('Q', layer.selectedOptions[0].dataset.code || '');
            } else if (!active.get('selectedId') || keyword.value.trim() !== (active.get('Q') || '')) params.delete('selectedId');
        }
        params.delete('LayerId'); params.delete('Page');
        params.set('tab', tabValue(currentKind)); params.set(pageKey(currentKind), '1');
        params.set('q' + currentKind, params.get('Q') || '');
        params.set('selected' + currentKind, params.get('selectedId') || '');
        active = params; editHistoryOpen = false; syncForms(); saveUrl(true); refresh(); closeSuggestions();
    }
    function pickSuggestion(index) {
        const row = candidateRows[index];
        if (!row) return;
        layer.value = '';
        executeSearch({ selection: row });
    }
    async function suggest() {
        closeSuggestions();
        const q = keyword.value.trim();
        if (currentKind === 'Item' || !q || composing || document.activeElement !== keyword) return;
        const request = new AbortController(); suggestionRequest = request;
        const kind = currentKind;
        const params = new URLSearchParams({ kind, q });
        if (warehouse.value) params.set('warehouseId', warehouse.value);
        if (zone.value) params.set('zoneId', zone.value);
        try {
            const response = await fetch(m.baseUrl + '/Suggestions?' + params, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (!response.ok || response.redirected) throw new Error();
            const rows = await response.json();
            if (request !== suggestionRequest || kind !== currentKind || keyword.value.trim() !== q || document.activeElement !== keyword) return;
            if (!rows.length) return;
            candidateRows = rows;
            rows.forEach((row, index) => {
                const item = node('div', 'kt-menu-item');
                const button = node('button', 'kt-menu-link min-w-0 text-start hover:bg-muted focus:bg-muted focus:outline-none');
                const content = node('span', 'flex flex-col gap-0.5 min-w-0 w-full');
                let specification = row.specification || '';
                if (row.name && specification.startsWith(row.name + ' / ')) specification = specification.slice(row.name.length + 3);
                else if (specification === row.name) specification = '';
                content.append(node('span', 'text-sm font-medium text-mono truncate', row.name || row.code),
                    node('span', 'text-xs text-secondary-foreground truncate', row.code));
                if (specification) content.appendChild(node('span', 'text-xs text-secondary-foreground truncate', specification));
                if (row.context) content.appendChild(node('span', 'text-xs text-secondary-foreground truncate', row.context));
                button.title = [row.name, row.code, specification, row.context].filter(Boolean).join(' / ');
                button.type = 'button'; button.tabIndex = -1; button.id = 'stock-suggestion-' + index;
                button.dataset.suggestionIndex = String(index);
                button.setAttribute('role', 'option'); button.setAttribute('aria-selected', 'false');
                button.appendChild(content); item.appendChild(button); suggestions.appendChild(item);
            });
            suggestions.hidden = false;
            if (suggestions.hasAttribute('popover')) suggestions.showPopover();
            positionSuggestions(); keyword.setAttribute('aria-expanded', 'true');
        } catch (error) {
            if (error.name !== 'AbortError' && request === suggestionRequest) {
                message.textContent = text('Error'); message.hidden = false;
            }
        } finally {
            // Keep the visible options, but never abort an already completed request.
            // An older request must not clear a newer request's controller.
            if (suggestionRequest === request) suggestionRequest = null;
        }
    }
    // pointerdown precedes blur; retain input focus until the delegated click selects.
    suggestions.addEventListener('pointerdown', event => {
        if (event.target.closest('[data-suggestion-index]')) event.preventDefault();
        event.stopPropagation();
    });
    suggestions.addEventListener('click', event => {
        event.preventDefault(); event.stopPropagation();
        const option = event.target.closest('[data-suggestion-index]');
        if (option && suggestions.contains(option)) pickSuggestion(Number(option.dataset.suggestionIndex));
    });
    keyword.addEventListener('input', () => {
        if (keyword.value.trim() !== (active.get('Q') || '')) forgetSelection();
        active.set('Q', keyword.value.trim()); active.set('q' + currentKind, keyword.value.trim());
        filter.elements.namedItem('Q').value = keyword.value; saveUrl(!editHistoryOpen); editHistoryOpen = true;
        closeSuggestions();
        if (!composing) suggestionTimer = setTimeout(suggest, 160);
    });
    keyword.addEventListener('compositionstart', () => { composing = true; closeSuggestions(); });
    keyword.addEventListener('compositionend', () => { composing = false; suggestionTimer = setTimeout(suggest, 160); });
    keyword.addEventListener('focus', () => { suggestionTimer = setTimeout(suggest, 160); });
    keyword.addEventListener('blur', event => { if (!suggestions.contains(event.relatedTarget)) closeSuggestions(); });
    keyword.addEventListener('keydown', event => {
        if (event.isComposing || composing) return;
        if (event.key === 'Escape') { event.preventDefault(); closeSuggestions(); return; }
        if (event.key === 'Enter') {
            event.preventDefault();
            if (!suggestions.hidden && suggestionIndex >= 0) pickSuggestion(suggestionIndex);
            else executeSearch();
            return;
        }
        if (suggestions.hidden || !['ArrowDown', 'ArrowUp'].includes(event.key)) return;
        const choices = [...suggestions.querySelectorAll('[role="option"]')];
        if (!choices.length) return;
        event.preventDefault();
        suggestionIndex = Math.max(0, Math.min(choices.length - 1, suggestionIndex + (event.key === 'ArrowDown' ? 1 : -1)));
        choices.forEach((choice, index) => {
            choice.classList.toggle('bg-muted', index === suggestionIndex);
            choice.setAttribute('aria-selected', String(index === suggestionIndex));
        });
        keyword.setAttribute('aria-activedescendant', choices[suggestionIndex].id);
        choices[suggestionIndex].scrollIntoView({ block: 'nearest' });
    });
    document.addEventListener('pointerdown', event => {
        if (event.target !== keyword && !suggestions.contains(event.target)) closeSuggestions();
    });
    window.addEventListener('resize', positionSuggestions);
    window.addEventListener('scroll', positionSuggestions, true);
    function zones() {
        const selected = active.get('ZoneId') || zone.value;
        zone.replaceChildren(new Option(text('AllZones'), ''));
        m.options.zones.filter(option => String(option.warehouseId) === warehouse.value).forEach(option => {
            zone.add(new Option(option.code + ' / ' + option.name, String(option.id)));
        });
        zone.disabled = !warehouse.value;
        if ([...zone.options].some(option => option.value === selected)) zone.value = selected;
    }
    async function layers(selected = '') {
        layerRequest?.abort();
        layer.replaceChildren(new Option(text('SelectLayer'), ''));
        layer.disabled = true;
        if (!warehouse.value || !zone.value || currentKind !== 'Layer') return;
        const request = new AbortController(); layerRequest = request;
        try {
            const params = new URLSearchParams({ warehouseId: warehouse.value, zoneId: zone.value });
            const response = await fetch(m.baseUrl + '/Layers?' + params, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (!response.ok || response.redirected) throw new Error();
            const rows = await response.json();
            if (request !== layerRequest || currentKind !== 'Layer') return;
            rows.forEach(row => {
                const option = new Option(row.code + ' / ' + row.name, String(row.id));
                option.dataset.code = row.code; layer.add(option);
            });
            layer.disabled = false;
            if ([...layer.options].some(option => option.value === selected)) layer.value = selected;
        } catch (error) {
            if (error.name !== 'AbortError' && request === layerRequest) {
                message.textContent = text('Error'); message.hidden = false;
            }
        }
    }
    for (const kind of kinds) {
        const resultPanel = document.querySelector('[data-stock-section="' + kind + '"]');
        const state = { kind, node: resultPanel, body: resultPanel.querySelector('tbody'), request: null };
        states.set(kind, state);
        resultPanel.querySelector('[data-stock-retry]').addEventListener('click', () => load(state, state.failedPage || pageNumber(kind)));
    }
    const itemTable = states.get('Item').node.querySelector('.gtec-stock-item-table');
    const photoHeader = itemTable.tHead.rows[0].cells[0];
    const syncItemStickyOffset = () => {
        const width = photoHeader.getBoundingClientRect().width;
        if (width > 0) itemTable.style.setProperty('--stock-item-photo-offset', width + 'px');
    };
    const itemColumnObserver = new ResizeObserver(syncItemStickyOffset);
    itemColumnObserver.observe(photoHeader);
    syncItemStickyOffset();
    function normalizeState() {
        if (!active.has(pageKey(currentKind)) && active.has('Page')) active.set(pageKey(currentKind), active.get('Page'));
        active.delete('Page');
        active.set('IncludeZero', String(active.get('IncludeZero')).toLowerCase() === 'true' ? 'true' : 'false');
        const allowedSorts = currentKind === 'Item' ? ['Code', 'Name', 'CodeDesc', 'NameDesc'] : ['Code', 'Name'];
        if (!allowedSorts.includes(active.get('Sort'))) active.set('Sort', currentKind === 'Item' ? 'Name' : 'Code');
        if (!['20', '50', '100'].includes(active.get('PageSize'))) active.set('PageSize', '20');
        if (!/^[1-9][0-9]*$/.test(active.get('selectedId') || '')) active.delete('selectedId');
        kinds.forEach(kind => active.set(pageKey(kind), String(pageNumber(kind))));
    }
    function showTab() {
        closeSuggestions(); normalizeState();
        active.set('tab', tabValue(currentKind));
        states.forEach(state => { state.node.hidden = state.kind !== currentKind; });
        document.querySelectorAll('[data-stock-mode]').forEach(radio => { radio.checked = radio.value === currentKind; });
        document.querySelectorAll('[data-stock-tab]').forEach(anchor => {
            const selected = anchor.dataset.stockTab === currentKind;
            anchor.classList.toggle('active', selected);
            if (selected) anchor.setAttribute('aria-current', 'page'); else anchor.removeAttribute('aria-current');
            const url = new URL(m.baseUrl, location.origin); url.search = active.toString();
            url.searchParams.set('tab', tabValue(anchor.dataset.stockTab));
            url.searchParams.set('Q', active.get('q' + anchor.dataset.stockTab) || '');
            url.searchParams.set('selectedId', active.get('selected' + anchor.dataset.stockTab) || '');
            anchor.href = url.toString();
        });
        document.querySelectorAll('[data-stock-item-sort]').forEach(option => { option.hidden = currentKind !== 'Item'; option.disabled = currentKind !== 'Item'; });
        document.querySelectorAll('[data-stock-item-filter]').forEach(el => { el.hidden = currentKind !== 'Item'; });
        document.querySelectorAll('[data-stock-legacy-filter]').forEach(el => { el.hidden = currentKind === 'Item'; });
        document.querySelector('[data-stock-layer-picker]').hidden = currentKind !== 'Layer';
        keyword.placeholder = text(currentKind === 'Layer' ? 'LocationSearchHelp' : currentKind === 'Bin' ? 'BinSearchHelp' : 'ItemSearchHelp');
        document.getElementById('stock-clear').href = m.baseUrl + '?tab=' + tabValue(currentKind) + '&PageSize=' + (active.get('PageSize') || '20');
        syncForms(); zones(); layers(currentKind === 'Layer' ? active.get('selectedId') || '' : '');
        saveUrl(); refresh();
    }
    function changeKind(kind) {
        if (kind === currentKind) return;
        active.set('q' + currentKind, active.get('Q') || '');
        active.set('selected' + currentKind, active.get('selectedId') || '');
        currentKind = kind;
        active.set('Q', active.get('q' + currentKind) || '');
        active.set('selectedId', active.get('selected' + currentKind) || '');
        active.set(pageKey(currentKind), '1');
        active.set('tab', tabValue(currentKind)); saveUrl(true); showTab();
    }
    document.querySelectorAll('[data-stock-tab]').forEach(anchor => anchor.addEventListener('click', event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        changeKind(anchor.dataset.stockTab);
    }));
    document.querySelectorAll('[data-stock-mode]').forEach(radio => radio.addEventListener('change', () => {
        if (radio.checked) changeKind(radio.value);
    }));
    quick.addEventListener('submit', event => { event.preventDefault(); executeSearch(); });
    filter.addEventListener('submit', event => { event.preventDefault(); executeSearch({ fromFilter: true }); });
    document.getElementById('stock-clear').addEventListener('click', event => {
        event.preventDefault(); executeSearch({ clear: true }); zones(); layers();
    });
    warehouse.addEventListener('change', () => {
        closeSuggestions(); active.set('ZoneId', ''); zone.value = ''; forgetSelection(); zones(); layers();
    });
    zone.addEventListener('change', () => { closeSuggestions(); forgetSelection(); layers(); });
    layer.addEventListener('change', () => {
        if (!layer.value) { forgetSelection(); keyword.value = ''; return; }
        executeSearch({ fromFilter: true });
    });
    document.querySelectorAll('[data-stock-size]').forEach(select => select.addEventListener('change', () => {
        active.set('PageSize', select.value); active.set(pageKey(currentKind), '1');
        syncForms(); saveUrl(true); refresh();
    }));
    window.addEventListener('popstate', () => {
        active = new URLSearchParams(location.search); editHistoryOpen = false;
        currentKind = ({ item: 'Item', location: 'Layer', bin: 'Bin' })[active.get('tab')] || 'Item';
        showTab();
    });
    const defaults = formParams(filter);
    for (const name of ['Q', 'WarehouseId', 'ZoneId', 'Storage', 'IncludeZero', 'Sort', 'PageSize', 'selectedId', 'BrandId', 'InventoryStatus', 'HasInventory', 'IsActive']) {
        if (!active.has(name)) active.set(name, name === 'Sort' && currentKind === 'Item' ? 'Name' : defaults.get(name) || '');
    }
    normalizeState(); showTab();
})();
