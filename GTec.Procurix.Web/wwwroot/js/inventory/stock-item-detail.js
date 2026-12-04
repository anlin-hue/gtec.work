(() => {
    'use strict';
    const boot = document.getElementById('item-boot');
    if (!boot) return;
    const { model: m } = JSON.parse(boot.textContent);
    const sections = ['stock', 'transaction'];
    const panels = new Map(sections.map(section => [section, document.querySelector('[data-item-panel="' + section + '"]')]));
    let query = new URLSearchParams(location.search);
    let generation = 0;
    const requests = new Map();
    const text = key => m.texts[key] || key;
    const node = (tag, cls, value) => { const el = document.createElement(tag); if (cls) el.className = cls; if (value != null) el.textContent = value; return el; };
    const save = (push = false) => { const url = new URL(location.href); url.search = query; if (push && url.href !== location.href) history.pushState(null, '', url); else history.replaceState(null, '', url); };
    const key = (section, name) => section + name;
    const page = section => Math.max(1, Math.min(1000000, Number(query.get(key(section, 'Page'))) || 1));
    function detailReturn(section) {
        const url = new URL(location.href);
        url.hash = section === 'stock' ? 'item-warehouses' : 'item-transaction';
        return url.pathname + url.search + url.hash;
    }
    function lookupLink(tab, id, code, warehouseId) {
        const params = new URLSearchParams({ tab, selectedId: id, Q: code, returnToItem: detailReturn('stock') });
        if (warehouseId) params.set('WarehouseId', warehouseId);
        return '/Inventory/StockLookup?' + params;
    }
    function cellLink(td, href, label) {
        const link = node('a', 'text-primary hover:underline', label);
        link.href = href;
        td.append(link);
    }
    function syncForms() {
        for (const [section, panel] of panels) {
            const form = panel.querySelector('[data-item-filter]');
            if (form) {
                [...form.elements].filter(el => el.name).forEach(el => { el.value = query.get(key(section, el.name)) || (el.name === 'Sort' ? 'Date' : ''); });
            }
            const size = query.get(key(section, 'PageSize'));
            panel.querySelector('[data-item-size]').value = ['20', '50', '100'].includes(size) ? size : '20';
        }
    }
    async function load(section) {
        requests.get(section)?.abort();
        const request = new AbortController(); requests.set(section, request);
        const token = generation;
        const panel = panels.get(section);
        const body = panel.querySelector('tbody');
        const feedback = panel.querySelector('[data-item-error]'); feedback.hidden = true;
        panel.setAttribute('aria-busy', 'true');
        const params = new URLSearchParams({ section });
        if (m.warehouseId) params.set("WarehouseId", m.warehouseId);
        const form = panel.querySelector('[data-item-filter]');
        if (form) {
            new FormData(form).forEach((value, name) => { if (value) params.set(name, value); });
        } else {
            params.set('Sort', query.get('stockSort') || 'Updated');
        }
        params.set('Page', page(section)); params.set('PageSize', panel.querySelector('[data-item-size]').value);
        try {
            const response = await fetch('/Inventory/StockLookup/ItemRows/' + m.id + '?' + params, { credentials:'same-origin', cache:'no-store', signal:request.signal });
            if (!response.ok || response.redirected) throw new Error();
            const data = await response.json();
            if (token !== generation || request !== requests.get(section)) return;
            const lastPage = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
            if (data.page > lastPage) { query.set(key(section,'Page'), lastPage); save(); return load(section); }
            body.replaceChildren();
            for (const row of data.items) {
                const tr = node('tr');
                const stamp = value => { if (!value) return '—'; const d = new Date(/Z$|[+-]\d\d:\d\d$/.test(value) ? value : value + 'Z'); return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString(); };
                const locationText = section === 'stock' && !row.locationCode ? '未指定' : row.location;
                const bin = row.bin ?? '未裝箱';
                const quantity = section === 'transaction' && row.quantity > 0 ? '+' + row.quantity : row.quantity;
                const values = section === 'stock'
                    ? [row.warehouse, locationText, bin, row.lotCode, m.statuses[row.status] || row.status, quantity, row.unit, stamp(row.updated)]
                    : [stamp(row.date), row.source, row.type, row.warehouse, locationText, bin, quantity, row.unit, row.reference, row.createdBy];
                values.forEach((value, index) => {
                    const td = node('td', 'whitespace-nowrap' + (index === 0 ? ' gtec-datatable-sticky-start'
                        : section === 'transaction' && index === values.length - 1 ? ' gtec-datatable-sticky-end' : ''));
                    if (section === 'stock' && index === 4) {
                        const color = row.status === 'Available' ? 'success' : row.status === 'Damaged' || row.status === 'Scrap' ? 'destructive' : 'warning';
                        td.append(node('span', 'kt-badge kt-badge-xs kt-badge-outline kt-badge-' + color, value));
                    } else if (section === 'stock' && index === 1 && row.locationCode && row.locationWarehouseId) {
                        cellLink(td, lookupLink('location', row.locationId, row.locationCode, row.locationWarehouseId), value);
                    } else if (section === 'stock' && index === 2 && row.binId && row.bin) {
                        cellLink(td, lookupLink('bin', row.binId, row.bin), value);
                    } else if (section === 'transaction' && index === 8 && row.sourceUrl) {
                        const url = new URL(row.sourceUrl, location.origin);
                        url.searchParams.set('returnUrl', detailReturn('transaction'));
                        if (value) td.append(node('span', 'block', value));
                        cellLink(td, url.pathname + url.search, '查看來源單據');
                    } else td.textContent = value ?? '—';
                    tr.append(td);
                });
                body.append(tr);
            }
            if (!data.items.length) { const td = node('td','text-center py-10 text-secondary-foreground',text('Empty')); td.colSpan = panel.querySelectorAll('thead th').length; const tr = node('tr'); tr.append(td); body.append(tr); }
            const first = data.items.length ? (data.page-1)*data.pageSize+1 : 0;
            panel.querySelector('[data-item-count]').textContent = text('FooterCount').replace('{0}',data.totalCount).replace('{1}',first).replace('{2}',data.items.length ? first+data.items.length-1 : 0);
            const pager = panel.querySelector('[data-item-pagination]'); pager.replaceChildren();
            function button(label, value, disabled, active = false) { const b = node('button','kt-datatable-pagination-button'+(active?' active':''),label); b.type='button'; b.disabled=disabled; if(active)b.setAttribute('aria-current','page'); b.addEventListener('click',()=>{query.set(key(section,'Page'),value);save(true);load(section);});pager.append(b); }
            button(text('Previous'),data.page-1,data.page<=1);
            for(let p=Math.max(1,data.page-2);p<=Math.min(lastPage,data.page+2);p++)button(String(p),p,p===data.page,p===data.page);
            button(text('Next'),data.page+1,!data.hasMore);
        } catch(error) { if (error.name !== 'AbortError' && token === generation && request === requests.get(section)) feedback.hidden = false; }
        finally { if(request === requests.get(section))panel.setAttribute('aria-busy','false'); }
    }
    const warehouseForm = document.querySelector('[data-item-warehouse-form]');
    warehouseForm.elements.namedItem('warehouseId').addEventListener('change', event => {
        const url = new URL(warehouseForm.action);
        url.search = query;
        for (const name of [...url.searchParams.keys()]) {
            if (name.toLowerCase() === 'warehouseid') url.searchParams.delete(name);
        }
        if (event.target.value) url.searchParams.set('warehouseId', event.target.value);
        url.searchParams.set('returnUrl', warehouseForm.elements.namedItem('returnUrl').value);
        url.searchParams.set('stockPage', '1');
        url.hash = 'item-warehouses';
        location.assign(url.href);
    });
    for (const [section, panel] of panels) {
        const form = panel.querySelector('[data-item-filter]');
        if (form) {
            form.elements.namedItem('Q').addEventListener('change', () => form.requestSubmit());
            form.addEventListener('submit',event=>{event.preventDefault();new FormData(form).forEach((value,name)=>query.set(key(section,name),value));query.set(key(section,'Page'),'1');save(true);load(section);});
            form.querySelector('[data-item-clear]').addEventListener('click',()=>{[...query.keys()].filter(name=>name.startsWith(section)).forEach(name=>query.delete(name));syncForms();save(true);load(section);});
        }
        panel.querySelector('[data-item-retry]').addEventListener('click',()=>load(section));
        panel.querySelector('[data-item-size]').addEventListener('change',event=>{query.set(key(section,'PageSize'),event.target.value);query.set(key(section,'Page'),'1');save(true);load(section);});
    }
    function refresh() {
        generation++;
        requests.forEach(request => request.abort());
        for (const name of [...query.keys()]) {
            if (['section', 'stockq', 'stocklocationid', 'stockbinid', 'stockstatus'].includes(name.toLowerCase())) query.delete(name);
        }
        save();
        syncForms();
        sections.forEach(load);
    }
    window.addEventListener('popstate', () => {
        query = new URLSearchParams(location.search);
        refresh();
    });
    document.getElementById('item-content').addEventListener('pointerdown', updateNavigationLink);
    document.getElementById('item-content').addEventListener('focusin', updateNavigationLink);
    document.getElementById('item-content').addEventListener('click', updateNavigationLink);
    function updateNavigationLink(event) {
        const link = event.target.closest('tbody a');
        if (!link) return;
        const url = new URL(link.href);
        const section = link.closest('[data-item-panel]').dataset.itemPanel;
        url.searchParams.set(section === 'stock' ? 'returnToItem' : 'returnUrl', detailReturn(section));
        link.href = url.pathname + url.search;
    }

    const links = [...document.getElementById('item-detail').querySelectorAll('[data-gtec-page-sidebar-shell] [data-kt-scrollspy-anchor]')];
    const sidebarSections = links.map(link => document.querySelector(link.hash));
    if (!sidebarSections.length || sidebarSections.some(section => !section)) return;

    function updateAnchorOffsets() {
        // Adjust the KTUI offsets when the last section is shorter than the viewport.
        const inset = parseFloat(getComputedStyle(sidebarSections[0]).scrollMarginTop);
        const root = document.scrollingElement;
        const maxScroll = root.scrollHeight - root.clientHeight;
        const first = Math.max(0, sidebarSections[0].offsetTop - inset);
        const last = sidebarSections.at(-1).offsetTop - inset;
        const start = Math.min(first, maxScroll);
        const ratio = last > start ? Math.min(1, (maxScroll - start) / (last - start)) : 1;

        sidebarSections.forEach((section, index) => {
            const destination = Math.floor(start + Math.max(0, section.offsetTop - inset - start) * ratio);
            links[index].dataset.ktScrollspyAnchorOffset = section.offsetTop - destination;
        });
    }

    new ResizeObserver(updateAnchorOffsets).observe(document.body);
    window.addEventListener('resize', updateAnchorOffsets);
    updateAnchorOffsets();
    refresh();
    const returnAnchor = links.find(link => link.hash === location.hash);
    if (returnAnchor) {
        window.addEventListener('load', () => {
            updateAnchorOffsets();
            returnAnchor.click();
        }, { once: true });
    }
})();
