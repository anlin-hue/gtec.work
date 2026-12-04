window.gtecInitSkuTransferDrawer = ({ root, mutate, canOpen, finish }) => {
    const element = document.getElementById('sku-transfer-drawer');
    if (!element) return;

    const drawer = window.KTDrawer.getOrCreateInstance(element);
    const get = key => element.querySelector('[data-transfer-' + key + ']');
    const form = get('form'), search = get('search'), results = get('results');
    const reason = form.elements.namedItem('reason'), target = form.elements.namedItem('targetId');
    const cross = form.elements.namedItem('confirmCrossCategory');
    const hide = (key, value) => get(key).classList.toggle('hidden', value);
    const error = message => { get('error').textContent = message; };
    const rows = new Map();
    let trigger, step, selected, preview, cursor, timer, request, generation = 0;
    let opened = false, loading = false, saving = false, previewing = false;
    const dirty = () => opened && reason.value !== '';

    function sync() {
        get('next').disabled = !selected || previewing;
        get('save').disabled = saving || !preview || preview.blocked || (preview.cross && !cross.checked);
        get('back').disabled = saving;
        get('more').disabled = loading;
        hide('more', cursor === null);
        get('loading').textContent = loading ? '載入中…' : rows.size ? '已載入 ' + rows.size + ' 筆' : '沒有符合的物料。';
        results.setAttribute('aria-busy', String(loading));
    }

    function showStep(value) {
        step = value;
        for (const panel of element.querySelectorAll('[data-transfer-step]'))
            panel.classList.toggle('hidden', Number(panel.dataset.transferStep) !== value);
        element.querySelector('h2').textContent = value === 1 ? '選擇目標物料' : '確認移轉';
        hide('next', value !== 1);
        hide('back', value !== 2);
        hide('save', value !== 2);
        sync();
    }

    function select(item) {
        if (selected?.id !== item.id) {
            preview = null;
            cross.checked = false;
        }
        selected = item;
        target.value = item.id;
        get('selected').textContent = '已選擇：' + item.code + ' / ' + item.text;
        for (const row of results.querySelectorAll('[data-transfer-target]')) {
            const active = Number(row.dataset.transferTarget) === item.id;
            row.setAttribute('aria-pressed', String(active));
            row.classList.toggle('border-primary', active);
            row.classList.toggle('bg-primary/5', active);
        }
        sync();
    }

    function cancelRequest() {
        clearTimeout(timer);
        generation++;
        request?.abort();
        request = null;
        loading = previewing = false;
    }

    async function fetchData(path, query, signal) {
        const url = new URL(path, location.origin);
        for (const [key, value] of Object.entries(query)) url.searchParams.set(key, value);
        const response = await fetch(url, { headers: { Accept: 'application/json' }, signal });
        if (!response.ok || response.redirected) throw new Error('無法取得移轉資料，請重試。');
        return response.json();
    }

    async function load() {
        if (!opened || step !== 1 || loading || cursor === null) return;
        const token = generation, controller = new AbortController();
        request = controller;
        loading = true;
        error('');
        sync();
        try {
            const data = await fetchData(form.dataset.searchUrl, { keyword: search.value.trim(), pageIndex: cursor }, controller.signal);
            if (generation !== token) return;
            for (const item of data.items) {
                if (rows.has(item.id)) continue;
                rows.set(item.id, item);
                const button = document.createElement('button');
                button.type = 'button';
                button.dataset.transferTarget = item.id;
                button.className = 'w-full shrink-0 text-start rounded-md border border-border bg-background px-4 py-2.5 hover:border-primary/50 break-words';
                button.setAttribute('aria-pressed', 'false');
                button.textContent = item.code + ' / ' + item.text;
                results.append(button);
            }
            cursor = data.next ?? null;
            if (selected) select(selected);
        } catch (failure) {
            if (generation === token) error(failure.message);
        } finally {
            if (generation === token) { loading = false; request = null; sync(); }
        }
    }

    search.addEventListener('input', () => {
        cancelRequest();
        cursor = 1;
        results.replaceChildren();
        results.scrollTop = 0;
        rows.clear();
        sync();
        timer = setTimeout(load, 300);
    });
    results.addEventListener('click', event => {
        const button = event.target.closest('[data-transfer-target]');
        if (button && !previewing) select(rows.get(Number(button.dataset.transferTarget)));
    });
    results.addEventListener('scroll', () => {
        if (results.scrollHeight - results.scrollTop - results.clientHeight < 80) void load();
    });
    get('more').addEventListener('click', load);

    get('next').addEventListener('click', async () => {
        if (!selected || previewing) return;
        cancelRequest();
        const token = generation, controller = new AbortController();
        request = controller;
        previewing = true;
        error('');
        sync();
        try {
            const data = await fetchData(form.dataset.previewUrl, { targetId: selected.id }, controller.signal);
            if (generation !== token) return;
            preview = data;
            const details = [
                '目標物料：' + data.targetProduct,
                '新代碼：' + data.code,
                '建議名稱：' + data.suggestedName,
                '分類：' + data.sourceCategory + ' → ' + data.targetCategory,
                '類型：' + data.sourceType + ' → ' + data.targetType,
                '基本單位：' + data.sourceUnit + ' → ' + data.targetUnit + (data.blocked ? '（不相容）' : '（相容）')
            ];
            get('preview').replaceChildren(...details.map(text => {
                const row = document.createElement('p');
                row.textContent = text;
                return row;
            }));
            get('warning').textContent = data.warning;
            hide('warning', !data.warning);
            hide('cross', !data.cross);
            showStep(2);
            get('preview').focus();
        } catch (failure) {
            if (generation === token) error(failure.message);
        } finally {
            if (generation === token) { request = null; previewing = false; sync(); }
        }
    });
    get('back').addEventListener('click', () => {
        error('');
        showStep(1);
        search.focus();
        if (!rows.size) void load();
    });
    cross.addEventListener('change', sync);
    function reasonError(message) {
        document.getElementById('transfer-reason-error').textContent = message;
        reason.setAttribute('aria-invalid', String(Boolean(message)));
        reason.classList.toggle('border-destructive', Boolean(message));
    }
    reason.addEventListener('input', () => reasonError(''));

    function reset() {
        cancelRequest();
        form.reset();
        rows.clear();
        results.replaceChildren();
        results.scrollTop = 0;
        get('preview').replaceChildren();
        get('selected').textContent = '尚未選擇目標物料';
        cursor = 1;
        preview = selected = null;
        error('');
        reasonError('');
        hide('discard', true);
        showStep(1);
    }
    function open(button) {
        if (opened) return;
        reset();
        trigger = button;
        opened = true;
        drawer.show();
        void load();
    }
    root.addEventListener('click', async event => {
        const button = event.target.closest('[data-open-transfer]');
        if (button && !opened && await canOpen()) open(button);
    });
    if (location.hash === '#sku-transfer') {
        history.replaceState(null, '', location.pathname + location.search);
        open(root.querySelector('[data-open-transfer]'));
    }
    drawer.on('shown', () => search.focus());
    drawer.on('hide', event => {
        if (saving) { event.cancel = true; return; }
        if (dirty()) {
            event.cancel = true;
            hide('discard', false);
            get('keep').focus();
        }
    });
    drawer.on('hidden', () => {
        opened = false;
        reset();
        const restore = trigger?.closest('.kt-menu-item')?.parentElement?.closest('.kt-menu-item')?.querySelector('.kt-menu-toggle');
        (restore || trigger)?.focus({ preventScroll: true });
        trigger = null;
    });
    get('keep').addEventListener('click', () => {
        hide('discard', true);
        (step === 2 ? reason : search).focus();
    });
    get('discard-ok').addEventListener('click', () => {
        reason.value = '';
        drawer.hide();
    });
    window.addEventListener('beforeunload', event => {
        if (dirty() && !saving) { event.preventDefault(); event.returnValue = ''; }
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (step !== 2 || get('save').disabled) return;
        if (!reason.value.trim()) {
            reasonError('請填寫移轉原因。');
            reason.focus();
            return;
        }
        saving = true;
        error('');
        sync();
        try {
            if (await mutate(form.action, new FormData(form), get('save'), '品項已移轉', false, error)) {
                reason.value = '';
                saving = false;
                drawer.hide();
                finish();
            }
        } finally { saving = false; sync(); }
    });
};
