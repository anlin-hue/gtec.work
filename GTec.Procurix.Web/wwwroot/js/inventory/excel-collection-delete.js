(() => {
    'use strict';
    function init() {
        const el = document.getElementById('excel-session-delete-modal');
        if (!el) return;
        const modal = () => window.KTModal.getInstance(el) || new window.KTModal(el);
        const form = el.querySelector('form'), confirm = el.querySelector('[data-delete-confirm]');
        const reason = el.querySelector('[data-delete-reason]'), summary = el.querySelector('[data-delete-summary]');
        let loading = false, sequence = 0;
        const fail = data => {
            modal().hide();
            window.gtecShowToast?.({type: 'destructive', message: data?.traceId
                ? `作業失敗，請稍後重試。錯誤追蹤碼：${data.traceId}` : '作業失敗，請稍後重試。'});
        };
        const blocked = data => { reason.textContent = data.reason || '此 Session 目前無法刪除，請重新整理後確認。'; confirm.disabled = true; };
        document.querySelectorAll('[data-excel-session-delete]').forEach(button => button.addEventListener('click', async () => {
            if (loading) return;
            const current = ++sequence;
            form.elements.id.value = button.dataset.excelSessionDelete;
            form.elements.version.value = ''; summary.hidden = true; confirm.disabled = true; reason.textContent = '讀取中…';
            modal().show();
            try {
                const url = new URL(el.dataset.previewUrl, window.location.origin); url.searchParams.set('id', form.elements.id.value);
                const response = await fetch(url, {headers: {'X-Requested-With': 'XMLHttpRequest'}, cache: 'no-store'});
                const data = await response.json(); if (current !== sequence) return;
                if (response.status === 409) { blocked(data); return; }
                if (!response.ok) { fail(data); return; }
                summary.hidden = false;
                el.querySelector('[data-delete-drafts]').textContent = `Draft：${data.draftCount} 筆`;
                el.querySelector('[data-delete-batches]').textContent = `匯入批次：${data.importBatchCount} 筆`;
                el.querySelector('[data-delete-files]').textContent = `匯入檔案：${data.importFileCount} 個`;
                const names = el.querySelector('[data-delete-filenames]'); names.replaceChildren();
                data.originalFilenames.forEach(name => { const li = document.createElement('li'); li.textContent = name; names.append(li); });
                el.querySelector('[data-delete-referenced]').textContent = data.referencedFileCount > 0
                    ? `其中 ${data.referencedFileCount} 個檔案仍被其他資料使用，將保留原始檔案。` : '';
                form.elements.version.value = data.version;
                if (!data.canDelete) { blocked(data); return; }
                reason.textContent = '請確認以下刪除內容。'; confirm.disabled = false;
            } catch (_) { if (current === sequence) fail(null); }
        }));
        form.addEventListener('submit', async event => {
            event.preventDefault(); if (confirm.disabled || loading) return;
            loading = true; confirm.disabled = true;
            const dismiss = [...el.querySelectorAll('[data-kt-modal-dismiss]')]; dismiss.forEach(b => b.disabled = true);
            try {
                const response = await fetch(form.action, {method: 'POST', body: new FormData(form), headers: {'X-Requested-With': 'XMLHttpRequest'}});
                const data = await response.json();
                if (response.status === 409) { blocked(data); return; }
                if (!response.ok) { fail(data); return; }
                // Same-page success must refresh the list, not just navigate to its fragment.
                const url = new URL(data.redirect, window.location.origin);
                if (url.pathname === window.location.pathname && url.search === window.location.search) {
                    window.location.hash = url.hash; window.location.reload();
                } else window.location.assign(url.href);
            } catch (_) { fail(null); }
            finally { loading = false; dismiss.forEach(b => b.disabled = false); }
        });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();
