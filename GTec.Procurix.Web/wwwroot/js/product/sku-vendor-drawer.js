// SKU relation UI only. KTUI owns the drawer, backdrop, keyboard and body-scroll lifecycle.
window.gtecInitSkuVendorDrawer = ({ root, form: masterForm, mutate, toast }) => {
    const element = document.getElementById('sku-vendor-drawer');
    if (!element || element.dataset.vendorInitialized === 'true') return;
    element.dataset.vendorInitialized = 'true';
    const form = element.querySelector('[data-vendor-drawer-form]');
    const drawer = window.KTDrawer.getOrCreateInstance(element);
    const get = key => element.querySelector('[data-vendor-' + key + ']');
    const field = name => form.elements.namedItem(name);
    const hidden = (control, value) => control.classList.toggle('hidden', value);
    let step = 1, selected = null, editing = false, opened = false, saving = false;
    let cursor = 0, loading = false, generation = 0, request, timer, opener, afterDiscard, baseline = ''; 
    const items = new Map();
    const snapshot = () => JSON.stringify(['partNumber', 'remark', 'active'].map(name => field(name).value));
    const dirty = () => opened && snapshot() !== baseline;
    const error = message => { get('error').textContent = message; hidden(get('error'), !message); };
    function abortSearch() { clearTimeout(timer); generation++; request?.abort(); request = null; loading = false; }
    function sync() {
        get('next').disabled = !selected || !!selected.relation || loading;
        get('more').disabled = loading || cursor === null;
        hidden(get('more'), cursor === null);
        get('save').disabled = saving;
        get('back').disabled = saving;
        get('loading').textContent = loading ? '載入中…' : items.size ? `已載入 ${items.size} 筆` : '沒有符合的供應商。';
        get('results').setAttribute('aria-busy', String(loading));
    }
    function showStep(value) {
        step = value;
        for (const panel of element.querySelectorAll('[data-vendor-step]')) hidden(panel, panel.dataset.vendorStep !== String(step));
        document.getElementById('sku-vendor-drawer-title').textContent = step === 1 ? '選擇供應商' : '供應商關聯資料';
        get('progress').textContent = `步驟 ${step} / 2`;
        hidden(get('next'), step !== 1); hidden(get('save'), step !== 2);
        hidden(get('back'), step !== 2 || editing);
        hidden(get('discard'), true); error(''); sync();
    }
    function render() {
        const list = get('results'); list.replaceChildren();
        for (const item of items.values()) {
            const row = document.createElement('div'); row.className = 'flex flex-col gap-2.5 shrink-0';
            const button = document.createElement('button'); button.type = 'button';
            // Same selectable button-row pattern as the existing Shared Master Picker.
            button.className = 'w-full shrink-0 text-start rounded-md border border-border bg-background px-4 py-2.5 hover:border-primary/50 hover:bg-muted/30';
            button.dataset.vendorSelect = String(item.id); button.disabled = !!item.relation;
            button.setAttribute('aria-pressed', String(selected?.id === item.id));
            button.classList.toggle('border-primary', selected?.id === item.id);
            button.classList.toggle('bg-primary/5', selected?.id === item.id);
            const title = document.createElement('div'); title.className = 'text-sm font-medium text-mono';
            title.textContent = [item.code, item.name].filter(Boolean).join(' / ');
            const meta = document.createElement('div'); meta.className = 'text-xs text-secondary-foreground mt-1';
            meta.textContent = '統編：' + (item.taxId || '—'); button.append(title, meta); row.append(button);
            if (item.relation) {
                const status = document.createElement('span'); status.className = 'kt-badge kt-badge-outline self-start';
                status.textContent = item.relation.active ? '已關聯' : '已有停用關聯'; row.append(status);
                if (!item.relation.active) {
                    const maintain = document.createElement('button'); maintain.type = 'button';
                    maintain.className = 'kt-btn kt-btn-sm kt-btn-outline self-start'; maintain.dataset.vendorReactivate = String(item.id);
                    maintain.textContent = '維護／重新啟用既有關聯'; row.append(maintain);
                }
            }
            list.append(row);
        }
        get('pending').textContent = selected ? '已選擇：' + [selected.code, selected.name].filter(Boolean).join(' / ') : '尚未選擇供應商';
    }
    async function load() {
        if (!opened || step !== 1 || loading || cursor === null) return;
        const token = generation, current = cursor, controller = new AbortController();
        request = controller; loading = true; error(''); sync();
        try {
            const url = new URL(form.dataset.searchUrl, location.origin);
            url.searchParams.set('keyword', get('search').value.trim()); url.searchParams.set('afterId', String(current));
            const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', signal: controller.signal, headers: { Accept: 'application/json' } });
            if (!response.ok || response.redirected) throw new Error(response.status === 403 ? '無權限查詢供應商。' : '供應商載入失敗，請重試。');
            const result = await response.json();
            if (token !== generation || !opened || controller.signal.aborted) return;
            if (!Array.isArray(result.items) || result.items.length > 30 || result.nextCursor != null && (!Number.isInteger(result.nextCursor) || result.nextCursor <= current)) throw new Error('供應商分頁資料無效，請重新搜尋。');
            for (const item of result.items) items.set(item.id, item);
            cursor = result.nextCursor ?? null; render();
        } catch (e) {
            if (token === generation && opened && e.name !== 'AbortError') error(e.message);
        } finally {
            if (token === generation) { loading = false; request = null; sync(); }
        }
    }
    function search() {
        abortSearch(); cursor = 0; items.clear(); selected = null;
        get('results').scrollTop = 0; render(); sync(); error('');
        timer = setTimeout(load, 300);
    }
    function relation(item, existing) {
        const keepDraft = !existing && field('vendorId').value && !field('relationId').value;
        selected = item; editing = !!existing;
        field('vendorId').value = String(item.id); field('relationId').value = existing?.id || '';
        get('name').value = [item.code, item.name].filter(Boolean).join(' / ');
        if (!keepDraft) {
            field('partNumber').value = existing?.partNumber || ''; field('remark').value = existing?.remark || '';
            field('active').value = existing ? String(existing.active) : 'true'; baseline = snapshot();
        }
        showStep(2); get('name').focus();
    }
    root.addEventListener('click', event => {
        const trigger = event.target.closest('[data-vendor-add],[data-vendor-edit]');
        if (!trigger || opened || saving) return;
        abortSearch(); form.reset(); items.clear(); selected = null; cursor = 0; editing = false;
        get('search').value = ''; get('results').scrollTop = 0;
        form.querySelectorAll('[aria-invalid]').forEach(control => { control.removeAttribute('aria-invalid'); control.classList.remove('border-destructive'); });
        form.querySelectorAll('[data-valmsg-for]').forEach(control => control.textContent = '');
        baseline = snapshot(); afterDiscard = null; opener = trigger; opened = true; render(); showStep(1);
        if (trigger.hasAttribute('data-vendor-edit')) relation({ id: Number(trigger.dataset.vendorEdit), code: trigger.dataset.vendorCode, name: trigger.dataset.vendorName }, { id: trigger.dataset.relationId, partNumber: trigger.dataset.partNumber, remark: trigger.dataset.remark, active: trigger.dataset.active === 'true' });
        drawer.show(); if (step === 1) load();
    });
    get('search').addEventListener('input', search);
    get('results').addEventListener('scroll', () => {
        const box = get('results'); if (box.scrollHeight - box.scrollTop - box.clientHeight < 80) load();
    });
    get('results').addEventListener('click', event => {
        const select = event.target.closest('[data-vendor-select]'), reactivate = event.target.closest('[data-vendor-reactivate]');
        if (select) { const item = items.get(Number(select.dataset.vendorSelect)); if (item && !item.relation) { selected = item; render(); sync(); } }
        if (reactivate) { const item = items.get(Number(reactivate.dataset.vendorReactivate)); if (item?.relation && !item.relation.active) {
            const openExisting = () => { abortSearch(); relation(item, item.relation); };
            if (dirty()) { afterDiscard = openExisting; hidden(get('discard'), false); get('keep').focus(); } else openExisting();
        } }
    });
    get('more').addEventListener('click', load);
    get('next').addEventListener('click', () => { if (selected && !selected.relation && !loading) relation(selected, null); });
    get('back').addEventListener('click', () => { if (!saving && !editing) { showStep(1); get('search').focus(); } });
    // All dismiss paths (including native Esc/backdrop) pass through KTUI's cancellable hide event.
    drawer.on('hide', event => {
        if (saving) { event.cancel = true; return; }
        if (dirty()) { event.cancel = true; afterDiscard = () => drawer.hide(); hidden(get('discard'), false); get('keep').focus(); }
    });
    drawer.on('shown', () => { if (step === 1) get('search').focus(); else get('name').focus(); });
    drawer.on('hidden', () => {
        abortSearch();
        const trigger = opener;
        opened = false;
        opener = null;
        afterDiscard = null;
        selected = null;
        editing = false;
        cursor = 0;
        items.clear();
        form.reset();
        get('search').value = '';
        get('results').scrollTop = 0;
        baseline = snapshot();
        render();
        showStep(1);
        (trigger?.isConnected ? trigger : root.querySelector('[data-vendor-add]'))?.focus({ preventScroll: true });
    });
    get('keep').addEventListener('click', () => { hidden(get('discard'), true); (step === 1 ? get('search') : field('partNumber')).focus(); });
    get('discard-ok').addEventListener('click', () => { baseline = snapshot(); const action = afterDiscard; afterDiscard = null; hidden(get('discard'), true); action?.(); });
    window.addEventListener('beforeunload', event => { if (dirty()) { event.preventDefault(); event.returnValue = ''; } });
    form.addEventListener('submit', async event => {
        event.preventDefault(); if (saving || step !== 2 || !selected) return;
        let invalid;
        for (const control of [field('partNumber'), field('remark'), field('active')]) {
            const bad = !control.checkValidity(); control.setAttribute('aria-invalid', String(bad)); control.classList.toggle('border-destructive', bad);
            form.querySelector('[data-valmsg-for="' + control.name + '"]').textContent = bad ? control.validationMessage : '';
            if (bad && !invalid) invalid = control;
        }
        if (invalid) { invalid.focus(); return; }
        // Vendor identity comes only from the selected row/read-only edit context, never from an editable picker.
        field('vendorId').value = String(selected.id);
        saving = true; error(''); sync();
        const controls = [...form.querySelectorAll('input,textarea,select')];
        const data = new FormData(form);
        controls.forEach(control => control.disabled = true);
        try {
            if (await mutate(form.action, data, get('save'))) {
                baseline = snapshot(); saving = false; drawer.hide(); toast('供應商關聯已儲存');
            } else error('關聯未儲存，請確認資料與權限後再試。');
        } finally { controls.forEach(control => control.disabled = false); saving = false; sync(); }
    });
};
