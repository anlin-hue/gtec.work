(() => {
    function init() {
        document.querySelectorAll('[data-document-name-translate="true"]').forEach(button => {
            if (button.dataset.ready === 'true') return;
            button.dataset.ready = 'true';
            button.addEventListener('click', async () => {
                if (button.disabled) return;
                const form = button.closest('form');
                const source = form?.elements.namedItem(button.dataset.sourceField);
                const target = form?.elements.namedItem(button.dataset.targetField);
                if (!source || !target) return;
                const notify = (type, message) => {
                    if (window.gtecShowToast) window.gtecShowToast({ type, title: button.dataset.error, message });
                    else window.alert(message);
                };
                if (!source.value.trim()) { notify('destructive', button.dataset.required); source.focus(); return; }
                if (target.value.trim() && !window.confirm(button.dataset.confirm)) return;
                const before = target.value;
                const sourceBefore = source.value;
                const label = button.textContent;
                button.disabled = true; button.textContent = button.dataset.busy;
                try {
                    const body = new URLSearchParams({ source: sourceBefore.trim(), module: button.dataset.module,
                        isEdit: button.dataset.isEdit, documentId: button.dataset.documentId || '',
                        categoryId: button.dataset.categoryField ? form.elements.namedItem(button.dataset.categoryField)?.value || '' : '',
                        __RequestVerificationToken: form.elements.namedItem('__RequestVerificationToken')?.value || '' });
                    const response = await fetch(button.dataset.url, { method: 'POST', credentials: 'same-origin',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded;charset=UTF-8' }, body: body.toString() });
                    const result = await response.json();
                    if (!response.ok || !result.success || !result.translation) throw new Error(result.message || button.dataset.error);
                    // Do not replace text edited while the request was running without another confirmation.
                    if ((target.value !== before || source.value !== sourceBefore) && !window.confirm(button.dataset.confirm)) return;
                    if (target.maxLength > 0 && result.translation.length > target.maxLength) throw new Error(button.dataset.error);
                    target.value = result.translation;
                    target.dispatchEvent(new Event('input', { bubbles: true }));
                    target.dispatchEvent(new Event('change', { bubbles: true }));
                    if (window.gtecShowToast) window.gtecShowToast({ type: 'success', title: button.dataset.success, message: button.dataset.success });
                    else window.alert(button.dataset.success);
                } catch (error) { notify('destructive', error.message || button.dataset.error); }
                finally { button.disabled = false; button.textContent = label; }
            });
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, { once: true });
    else init();
})();
