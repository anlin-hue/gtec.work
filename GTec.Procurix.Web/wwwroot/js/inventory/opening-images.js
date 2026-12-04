(function () {
    'use strict';
    const form = document.getElementById('opening-image-selection');
    if (!form) return;
    const boxes = Array.from(form.querySelectorAll('.opening-image-checkbox:not(:disabled)'));
    const warn = message => {
        ['opening-image-selection-error', 'opening-image-recognition-error', 'opening-image-upload-error'].forEach(id => {
            const el = document.getElementById(id); if (el) { el.textContent = message; el.classList.toggle('hidden', !message); }
        });
    };
    const selected = () => boxes.filter(x => x.checked).map(x => x.value);
    const provider = document.getElementById('opening-image-provider');
    const run = document.getElementById('opening-image-confirm-run');
    const summary = document.getElementById('opening-image-recognition-summary');
    const modal = id => {
        const el = document.getElementById(id);
        return el && window.KTModal ? (window.KTModal.getInstance?.(el) || new window.KTModal(el)) : null;
    };
    const describe = () => { if (summary) summary.textContent = `已選 ${selected().length} 張 · ${provider?.selectedOptions[0]?.textContent || '尚未選擇 AI'}`; };
    document.getElementById('opening-image-all')?.addEventListener('change', event => {
        boxes.forEach((box, i) => { box.checked = event.target.checked && i < 10; }); describe();
    });
    boxes.forEach(box => box.addEventListener('change', () => {
        if (selected().length > 10) { box.checked = false; warn('每次最多選擇 10 張圖片。'); } describe();
    }));
    provider?.addEventListener('change', describe);
    document.getElementById('opening-image-run')?.addEventListener('click', describe);
    form.addEventListener('submit', event => {
        if (!selected().length || selected().length > 10) { event.preventDefault(); warn('請選擇 1 至 10 張圖片。'); }
    });
    const uploadForm = document.getElementById('opening-image-upload-form');
    uploadForm?.addEventListener('submit', async event => {
        event.preventDefault();
        if (uploadForm.dataset.busy === 'true') return;
        const files = Array.from(document.getElementById('opening-images')?.files || []);
        if (!files.length || files.length > 10 || files.some(x => !x.size || x.size > 6 * 1024 * 1024)) {
            warn('請選擇 1 至 10 張圖片，每張須大於 0 且不超過 6 MB。'); return;
        }
        uploadForm.dataset.busy = 'true';
        const button = uploadForm.querySelector('button[type="submit"]'); button.disabled = true;
        const batchId = uploadForm.querySelector('input[name="batchId"]').value;
        const token = uploadForm.querySelector('input[name="__RequestVerificationToken"]').value;
        modal('opening-image-upload')?.hide(); warn('');
        const results = []; const started = Date.now(); let position = 0;
        const update = () => window.GTecLoading?.update({ title: '保存盤點圖片', message: `${position + 1} / ${files.length} · 已耗用 ${Math.floor((Date.now() - started) / 1000)} 秒 · 只上傳保存，不執行 AI` });
        window.GTecLoading?.show({ title: '保存盤點圖片', message: '準備上傳...' });
        const timer = window.setInterval(update, 1000);
        try {
            // One desktop upload request per image avoids proxy aggregate request limits. No offline persistence.
            for (position = 0; position < files.length; position++) {
                update(); const data = new FormData();
                data.append('batchId', batchId); data.append('__RequestVerificationToken', token);
                data.append('files', files[position]); data.append('ajax', 'true');
                try {
                    const response = await fetch(uploadForm.action, { method: 'POST', body: data, credentials: 'same-origin' });
                    if (!(response.headers.get('content-type') || '').includes('application/json')) throw new Error('上傳未完成，請確認登入／服務狀態。');
                    const result = await response.json();
                    if (!response.ok || !result.ok) throw new Error(result.message || '上傳失敗。');
                    results.push({ fileName: files[position].name, success: result.uploaded === 1, message: result.uploaded === 1 ? '已保存，待辨識' : result.messages.join('；') });
                } catch (ex) { results.push({ fileName: files[position].name, success: false, message: ex.message || '上傳失敗。' }); }
            }
        } finally {
            window.clearInterval(timer); window.GTecLoading?.hide(); delete uploadForm.dataset.busy; button.disabled = false;
        }
        document.getElementById('opening-image-results-title').textContent = '圖片保存結果';
        document.getElementById('opening-image-results-summary').textContent = `成功 ${results.filter(x => x.success).length}／失敗 ${results.filter(x => !x.success).length} · 原圖保存完成，尚未執行 AI`;
        const body = document.getElementById('opening-image-results-body'); body.replaceChildren();
        results.forEach(result => { const row = document.createElement('p'); row.textContent = `${result.fileName} · ${result.message}`; body.append(row); });
        const resultsModal = modal('opening-image-results');
        if (resultsModal) resultsModal.show(); else window.location.href = form.dataset.refreshUrl;
    });
    run?.addEventListener('click', async () => {
        const ids = selected();
        if (!ids.length || ids.length > 10 || !provider?.value) { warn('請選擇 1 至 10 張圖片及支援圖片的 Provider。'); return; }
        const eligible = new Set(['PendingRecognition', 'Recognized', 'NeedsReview', 'Recognizing']);
        if (boxes.some(box => box.checked && !eligible.has(box.dataset.imageStatus))) {
            warn('所選圖片尚未上傳完成或已匯入；請改選待辨識／可重新辨識的圖片。'); return;
        }
        if (run.dataset.busy === 'true') return;
        run.dataset.busy = 'true'; run.disabled = true;
        warn('');
        const code = provider.value;
        const replace = document.getElementById('opening-image-replace')?.checked || false;
        const token = document.querySelector('#opening-image-csrf input[name="__RequestVerificationToken"]')?.value || '';
        modal('opening-image-recognize')?.hide();
        const started = Date.now(); let current = 0;
        const update = () => window.GTecLoading?.update({ title: '批次 AI 圖片辨識', message: `${current + 1} / ${ids.length} · ${provider.selectedOptions[0].textContent} · 已耗用 ${Math.floor((Date.now() - started) / 1000)} 秒 · 正在辨識圖片` });
        window.GTecLoading?.show({ title: '批次 AI 圖片辨識', message: '正在準備所選圖片...' });
        const timer = window.setInterval(update, 1000); const results = [];
        try {
            // Sequential short requests persist each image independently; no offline queue or background sync.
            for (current = 0; current < ids.length; current++) {
                update();
                const data = new FormData();
                data.append('__RequestVerificationToken', token); data.append('batchId', form.dataset.batchId);
                data.append('images', ids[current]); data.append('provider', code); data.append('replaceResults', String(replace));
                try {
                    const response = await fetch(form.dataset.recognizeUrl, { method: 'POST', body: data, credentials: 'same-origin' });
                    if (!(response.headers.get('content-type') || '').includes('application/json')) throw new Error('無法取得辨識回應，請重新登入或確認服務狀態。');
                    const result = await response.json();
                    if (!response.ok || !result.ok) throw new Error(result.message || '圖片辨識未完成。');
                    results.push(...result.results);
                } catch (err) { results.push({ imageId: ids[current], success: false, message: err.message || '圖片辨識失敗。' }); }
            }
        } finally {
            window.clearInterval(timer); window.GTecLoading?.hide(); run.disabled = false; delete run.dataset.busy;
        }
        document.getElementById('opening-image-results-title').textContent = 'AI 辨識結果';
        const body = document.getElementById('opening-image-results-body'); body.replaceChildren();
        let totalUsd = 0; let allCostsKnown = true;
        results.forEach(result => {
            const card = document.createElement('div'); card.className = 'rounded-lg border border-border p-4 grid gap-2';
            const text = document.createElement('p'); text.textContent = `圖片 #${result.imageId} · ${result.success ? '成功' : '失敗'} · ${result.message}`; card.append(text);
            const e = result.execution;
            if (e) {
                const usage = document.createElement('p'); usage.className = 'text-sm text-secondary-foreground';
                usage.textContent = `${e.Provider} / ${e.Model} · ${(e.DurationMs / 1000).toFixed(1)} 秒 · Input ${e.InputTokens} / Output ${e.OutputTokens} tokens · USD ${e.CostUsd === null ? '費率未設定' : e.CostUsd}`;
                card.append(usage); if (e.CostUsd === null) allCostsKnown = false; else totalUsd += Number(e.CostUsd);
            } else allCostsKnown = false;
            body.append(card);
        });
        document.getElementById('opening-image-results-summary').textContent = `成功 ${results.filter(x => x.success).length}／失敗 ${results.filter(x => !x.success).length} · 總耗時 ${Math.floor((Date.now() - started) / 1000)} 秒 · ${allCostsKnown ? `估計 USD ${totalUsd.toFixed(6)}` : '總費用請參考 AI 使用紀錄（含失敗呼叫）'}`;
        const resultModal = modal('opening-image-results');
        if (resultModal) resultModal.show(); else { window.location.href = form.dataset.refreshUrl; }
    });
})();
