// Shared Product/SKU attribute rows for Desktop Edit and the receive draft.
window.gtecProductAttributes = function (editor) {
    const picker = editor.querySelector('[data-attribute-picker]');
    const container = editor.querySelector('[data-attribute-rows]');
    const create = editor.dataset.attributeCreateLayout === "true";
    const sku = editor.dataset.skuAttributeLayout === "true";
    const masters = JSON.parse(editor.querySelector('[data-attribute-masters]').textContent);
    let required = new Set(masters.filter(master => master.required).map(master => master.id));
    const rows = () => [...container.querySelectorAll('[data-attribute-row]')];
    function reindex() {
        rows().forEach((row, index) => {
            for (const field of row.querySelectorAll('[name]'))
                field.name = field.name.replace(/Attributes\[\d+\]/, 'Attributes[' + index + ']');
            const field = row.querySelector('input:not([type=hidden]),select');
            const feedback = row.querySelector('[data-attribute-message],[data-valmsg-for]');
            if (feedback) feedback.dataset.valmsgFor = field.name;
        });
    }
    function add(id) {
        const master = masters.find(item => item.id === Number(id));
        if (!master || rows().some(row => Number(row.dataset.attributeId) === master.id)) return false;
        const row = document.createElement('div');
        row.className = (create ? 'kt-form-item flex flex-col gap-2.5' : 'grid grid-cols-1 lg:grid-cols-3 gap-3') + (sku ? ' pb-5' : ' border-b border-border pb-5');
        row.dataset.attributeRow = '';
        row.dataset.attributeId = id;
        row.dataset.requiredAttribute = String(required.has(master.id));
        const label = document.createElement(create ? 'label' : 'span');
        label.className = 'kt-form-label';
        label.textContent = master.text;
        if (required.has(master.id) || (create && master.type.toUpperCase() === "OPTION")) {
            const marker = document.createElement('span');
            marker.className = 'text-destructive';
            marker.textContent = ' *';
            label.append(marker);
        }
        const key = document.createElement('input');
        key.type = 'hidden';
        key.name = 'Attributes[0].AttributeId';
        key.value = id;
        const box = document.createElement('div');
        box.className = create ? 'flex flex-col gap-2.5' : 'kt-form-item flex flex-col gap-2.5 lg:col-span-2';
        const type = master.type.toUpperCase();
        const boolean = ['BOOL', 'BOOLEAN'].includes(type);
        const field = document.createElement(boolean || type === 'OPTION' ? 'select' : 'input');
        field.className = field.tagName === 'SELECT' ? 'kt-select' : 'kt-input';
        field.setAttribute('aria-label', master.text);
        if (create) {
            field.id = 'CreateAttributeMaster-' + master.id;
            label.htmlFor = field.id;
        }
        const part = ['NUMBER', 'DECIMAL', 'INTEGER'].includes(type) ? 'Number'
            : boolean ? 'Boolean' : ['DATE', 'DATETIME'].includes(type) ? 'Date' : 'Text';
        field.name = 'Attributes[0].' + part;
        field.required = required.has(master.id) || type === 'OPTION';
        if (part === 'Number') field.inputMode = 'decimal';
        if (part === 'Date') field.type = 'date';
        if (part === 'Text' && field.tagName === 'INPUT') field.maxLength = 1000;
        if (boolean)
            for (const [value, text] of [['', '未指定'], ['true', '是'], ['false', '否']])
                field.add(new Option(text, value));
        if (type === 'OPTION') {
            field.add(new Option('選擇主檔選項', ''));
            for (const choice of master.options) field.add(new Option(choice, choice));
        }
        const message = document.createElement('span');
        message.className = 'kt-form-message text-destructive';
        message.dataset.attributeMessage = '';
        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'kt-btn kt-btn-sm kt-btn-outline self-start';
        remove.dataset.removeAttribute = '';
        remove.textContent = '移除關聯';
        if (sku) {
            const heading = document.createElement('div');
            heading.className = 'flex items-center justify-between gap-2.5';
            heading.append(label, remove);
            row.append(heading, key, box);
            box.append(field, message);
        } else {
            row.append(label, key, box);
            box.append(field, message, remove);
        }
        container.append(row);
        reindex();
        return true;
    }
    function requireRows(ids) {
        required = new Set(ids);
        for (const row of rows()) {
            const master = masters.find(item => item.id === Number(row.dataset.attributeId));
            const field = row.querySelector('input:not([type=hidden]),select');
            row.dataset.requiredAttribute = String(required.has(master.id));
            field.required = required.has(master.id) || master.type.toUpperCase() === 'OPTION';
            const label = row.querySelector('.kt-form-label');
            label.textContent = master.text;
            if (required.has(master.id) || (create && master.type.toUpperCase() === "OPTION")) {
                const marker = document.createElement('span');
                marker.className = 'text-destructive';
                marker.textContent = ' *';
                label.append(marker);
            }
        }
        for (const id of required) add(id);
    }
    return { picker, rows, add, reindex, requireRows, clear: () => container.replaceChildren() };
};

