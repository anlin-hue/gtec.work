/* 654 Online Only. Photo retry is page-memory only; original bytes are never replaced by preview compression. */
(() => {
    'use strict';
    const root = document.getElementById('capture-mobile'); if (!root) return;
    const id = Number(root.dataset.sessionId), base = '/Pwa/Capture/', ui = JSON.parse(document.getElementById('capture-ui').textContent);
    const $ = x => document.getElementById(x), t = x => ui[x] || x;
    const token = root.querySelector('[name="__RequestVerificationToken"]').value;
    let context, current, previous, pending, pendingUrl, continuous = false, continuousCount = 0, sameItem = null;
    let busy = false, page = 1, listRows = [], dragged, picker, scanTarget, scanControls, scanOpening = false, nextAction, desiredLocation, keepBatch = false;
    const selected = new Set(), picked = new Map();
    const stepper = window.KTStepper.getInstance($('mobile-wizard')) || new window.KTStepper($('mobile-wizard'));
    const modal = name => window.KTModal.getInstance($(name)) || new window.KTModal($(name));
    const drawer = name => window.KTDrawer.getInstance($(name)) || new window.KTDrawer($(name));
    const show = (x, yes) => $(x).classList.toggle('hidden', !yes);
    const escape = x => String(x ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    function notice(message, kind = 'info') {
        const el = $('mobile-message'); el.className = 'kt-alert kt-alert-' + (kind === 'error' ? 'danger' : kind); el.textContent = message;
        el.setAttribute('role', kind === 'error' ? 'alert' : 'status');
        if (kind === 'success') window.gtecShowToast?.({ title: t('Saved'), message, type: 'success', timeout: 2000 });
    }
    async function api(path, data, method = data === undefined ? 'GET' : 'POST') {
        if (!navigator.onLine) throw Object.assign(new Error(t('OnlineOnly')), { offline: true });
        const headers = { 'RequestVerificationToken': token, 'Accept': 'application/json' };
        if (data !== undefined && !(data instanceof FormData)) headers['Content-Type'] = 'application/json';
        let response;
        try { response = await fetch(base + path, { method, credentials: 'same-origin', cache: 'no-store', signal: AbortSignal.timeout(path.startsWith('AiStart/') ? 450000 : method === 'GET' ? 20000 : 60000), headers, body: data === undefined ? undefined : data instanceof FormData ? data : JSON.stringify(data) }); }
        catch (_) { throw Object.assign(new Error(t('OnlineOnly')), { offline: true }); }
        let value;
        try { value = await response.json(); } catch (_) { throw new Error(t('OnlineOnly')); }
        if (!response.ok) throw Object.assign(new Error(value.message || t('UploadFailed')), value, { status: response.status });
        return value;
    }
    async function guarded(work) {
        if (busy) return; busy = true; root.setAttribute('aria-busy', 'true');
        root.style.pointerEvents = 'none';
        try { await work(); }
        catch (e) {
            notice([e.message, ...(e.issues || []).map(x => x.message)].join('\n'), 'error');
            if (e.code === 'Concurrency') show('mobile-conflict', true);
        }
        finally { busy = false; root.removeAttribute('aria-busy'); root.style.pointerEvents = ''; updateReadOnly(); }
    }
    function setPicked(target, row) {
        $(target).value = row?.id ?? ''; $(target + '-name').value = row ? [row.code, row.name].filter(Boolean).join(' · ') : '';
        if (row) picked.set(target, row); else picked.delete(target);
    }
    const asDate = value => new Date(/(?:Z|[+-]\d{2}:\d{2})$/.test(value) ? value : value + 'Z');
    const num = target => $(target).value ? Number($(target).value) : null;
    function updateReadOnly() {
        if (!context) return;
        ['normal-photo', 'album-photo', 'continuous-mode', 'new-empty', 'save-defaults', 'rename-session', 'regenerate-name', 'pending-session', 'finish-session', 'change-location', 'change-bin'].forEach(x => $(x).disabled = !context.canEdit);
        const editable = context.canEdit && current?.canEdit;
        ['save-draft', 'finish-draft', 'append-photo', 'item-scan'].forEach(x => $(x).disabled = !editable);
        const stateEditable = !!(context.canEdit && current && !['Converted','Deleted'].includes(current.draft.statusCode) && (current.draft.statusCode !== 'Reviewed' || context.canReview));
        $('delete-draft').disabled = !stateEditable;
        $('exclude-draft').disabled = !stateEditable || !['Draft','PendingReview','Reviewed'].includes(current?.draft.statusCode);
        $('draft-form').querySelectorAll('input,select,button').forEach(x => x.disabled = !editable);
        show('receive-draft', !!(context.canReceive && context.canEdit && current && (current.canEdit || current.draft.statusCode === 'Reviewed')));
        show('quick-repeat', !!(context.canReceive && current && context.canEdit));
        show('restore-draft', !!(context.canRestore && context.canEdit && current && ['Deleted', 'Excluded'].includes(current.draft.statusCode)));
    }
    async function loadContext() {
        context = await api('Context/' + id); const s = context.session;
        $('environment-name').textContent = s.name; $('environment-status').textContent = context.status;
        $('environment-location').textContent = context.locationName; $('environment-bin').textContent = context.binName || t('Unspecified');
        $('environment-drafts').textContent = context.draftCount; $('environment-received').textContent = context.directReceiveCount;
        $('default-note').value = s.primaryLocationNote || ''; $('location-locked').checked = s.isLocationLocked;
        setPicked('default-location', s.primaryWarehouseLocationId ? { id: s.primaryWarehouseLocationId, name: context.locationName } : null);
        setPicked('default-bin', s.currentBinId ? { id: s.currentBinId, name: context.binName } : null);
        if (s.primaryWarehouseLocationId) {
            const rows = await api('Lookup/locations?exact=true&q=' + encodeURIComponent((context.locationName || '').split(' · ')[0]));
            const row = rows.find(x => x.id === s.primaryWarehouseLocationId); if (row) setPicked('default-location', row);
        }
        updateReadOnly();
    }
    function go(step) {
        if (step >= 2 && !current) { notice(t('NoPhotoDraft'), 'warning'); return; }
        show('mobile-wizard', true); show('draft-list', false); stepper.go(step + 1);
    }
    function payload(d = current?.draft) {
        return { itemId: num('item'), warehouseId: picked.get('draft-location')?.warehouseId || d?.warehouseId || null,
            warehouseLocationId: num('draft-location'), binId: num('draft-bin'), quantity: $('quantity').value === '' ? null : Number($('quantity').value),
            unitId: num('unit'), specification: $('specification').value || null, note: $('note').value || null,
            responsibleUserId: $('responsible').value || null, locationCardId: d?.locationCardId || null };
    }
    async function saveCurrent() {
        if (!current?.canEdit) return;
        const form = $('draft-form'); if (!form.reportValidity()) throw new Error(t('Confirm'));
        const input = payload();
        await api('Save/' + id, { version: context.version, changes: [{ id: current.draft.id, version: current.version, input }] });
        previous = structuredClone(input); if ($('same-item').checked) sameItem = { itemId: input.itemId, unitId: input.unitId, specification: input.specification }; else sameItem = null;
        await loadContext(); await loadDraft(current.draft.id, false); notice(t('Saved'), 'success');
    }
    async function fillReference(target, kind, value, locationId) {
        if (!value) { setPicked(target, null); return; }
        // Look up by existing code supplied from detail/list when known; selections have explicit lookup search.
        let row = picked.get(target); if (row?.id === value) return;
        const values = await api('Lookup/' + kind + '?q=&locationId=' + (locationId || '') + '&selectedId=' + encodeURIComponent(value));
        row = values.find(x => String(x.id) === String(value));
        setPicked(target, row || { id: value, name: String(value) });
    }
    async function loadDraft(draftId, navigate = true) {
        if (current?.draft.id !== draftId) aiHistoryPage = 1;
        current = await api('Draft/' + draftId); const d = current.draft;
        setPicked('item', current.item ? { id: current.item.id, code: current.item.code, name: current.item.name, unitId: current.item.baseUnitId, specification: current.item.specification } : null);
        $('quantity').value = d.quantity ?? ''; $('unit').value = d.unitId ?? ''; $('specification').value = d.specification || ''; $('note').value = d.note || '';
        await fillReference('draft-location', 'locations', d.warehouseLocationId); await fillReference('draft-bin', 'bins', d.binId, d.warehouseLocationId);
        await fillReference('responsible', 'users', d.responsibleUserId);
        $('item-info').textContent = ''; $('draft-status').textContent = current.status;
        const photos = $('draft-photos'); photos.replaceChildren();
        current.photos.forEach(p => {
            const box = document.createElement('div'); box.className = 'grid gap-2';
            const a = document.createElement('a'); a.href = p.url; a.target = '_blank'; a.rel = 'noopener';
            const img = document.createElement('img'); img.src = p.url + '?preview=true'; img.alt = t('Photo'); img.className = 'rounded-lg object-contain'; img.style.cssText = 'width:120px;height:100px'; a.append(img); box.append(a);
            if (p.isPrimary) { const badge = document.createElement('span'); badge.className = 'kt-badge kt-badge-outline'; badge.textContent = t('PrimaryPhoto'); box.append(badge); }
            if (current.canEdit && context.canEdit) ['PrimaryPhoto', 'RemovePhoto'].forEach(action => {
                const b = document.createElement('button'); b.type = 'button'; b.className = 'kt-btn kt-btn-outline kt-btn-sm'; b.textContent = t(action);
                b.onclick = () => { nextAction = async () => { await api('Photo/' + d.id, { version: current.version, photoId: p.id, remove: action === 'RemovePhoto' }); await loadContext(); await loadDraft(d.id, false); }; confirmAction(action, false); }; box.append(b);
            }); photos.append(box);
        });
        const summary = $('confirm-summary'); summary.replaceChildren();
        if (current.photos[0]) { const img = document.createElement('img'); img.src = current.photos[0].url + '?preview=true'; img.alt = t('Photo'); img.className = 'rounded-lg max-h-48 max-w-full'; summary.append(img); }
        const lines = [current.item ? current.item.code + ' · ' + current.item.name : t('Unspecified'), `${d.quantity ?? '—'} ${$('unit').selectedOptions[0]?.textContent || ''}`, $('draft-location-name').value, $('draft-bin-name').value, d.note, current.status, asDate(d.capturedAt).toLocaleString()];
        lines.filter(Boolean).forEach(x => { const p = document.createElement('p'); p.textContent = x; summary.append(p); });
        show('receive-success', !!current.formalLink);
        if (current.formalLink) { $('receipt-summary').textContent = t('ReceiveSuccess'); $('receipt-link').href = base + 'Receipt/' + d.id; }
        try { await loadAi(); } catch (e) { $('ai-summary').textContent = e.message; $('ai-run').disabled = true; }
        updateReadOnly(); if (navigate) go(current.canEdit ? 2 : 4);
    }
    let aiSelected = null, aiHistoryPage = 1;
    const requestKey = () => 'capture-ai-request-' + current.draft.id;
    function aiMetric(e) {
        return [t('Ai' + e.status), e.usageAvailable ? `${e.inputTokens} + ${e.outputTokens} (${e.cachedInputTokens}) Token` : t('AiUnknown'),
            e.costUsd == null ? 'USD ' + t('AiUnknown') : `USD ${Number(e.costUsd).toFixed(8)}`, `${(e.durationMs / 1000).toFixed(1)} ${t('AiDuration')}`, e.httpStatusCode == null ? '' : `HTTP ${e.httpStatusCode}`].filter(Boolean).join(' · ');
    }
    function renderAi(e) {
        aiSelected = e;
        $('ai-summary').textContent = e ? aiMetric(e) + (e.error ? ' · ' + e.error : '') : t('NoData');
        $('ai-result').replaceChildren();
        $('ai-retry').disabled = !context.canAi || !current.canEdit || !e || e.status === 'Running';
        $('ai-apply-all').disabled = !context.canAi || !current.canEdit || e?.status !== 'Completed';
        if (!e?.result) return;
        const r = e.result;
        const p = document.createElement('p'); p.textContent = [r.itemName, r.itemCode, r.barcode, r.evidence, r.confidence == null ? '' : t('AiConfidence') + ' ' + r.confidence].filter(Boolean).join(' · '); $('ai-result').append(p);
        const images = document.createElement('p'); images.textContent = t('AiPhotoInputs') + ': ' + e.photos.length; $('ai-result').append(images);
        const warning = document.createElement('p'); warning.className = 'text-warning'; warning.textContent = (r.warnings || []).map(x => ui['AiWarning' + x] || x).join(' · '); $('ai-result').append(warning);
        const label = document.createElement('label'); label.htmlFor = 'ai-item'; label.textContent = t('AiSelectItem'); $('ai-result').append(label);
        const select = document.createElement('select'); select.id = 'ai-item'; select.className = 'kt-select';
        select.add(new Option(t('AiSelectItem'), ''));
        r.items.forEach(x => select.add(new Option([x.code, x.name, ui['AiMatch' + x.matchReason] || x.matchReason].join(' · '), x.id)));
        select.disabled = !context.canAi || !current.canEdit || current.draft.itemId != null; $('ai-result').append(select);
        if (!r.items.length) { const n = document.createElement('p'); n.textContent = t('AiNoMatch'); $('ai-result').append(n); }
        const fields = [['ItemId', t('Item'), r.items.length ? t('AiSelectItem') : t('AiNoMatch')], ['Quantity', t('Quantity'), r.quantity], ['UnitId', t('Unit'), r.unit], ['Specification', t('Specification'), r.specification], ['Note', t('Note'), r.note]];
        fields.forEach(([field, label, value]) => {
            const row = document.createElement('div'); row.className = 'flex flex-wrap justify-between items-center gap-3';
            const text = document.createElement('span'); text.textContent = label + ': ' + (value ?? '—'); row.append(text);
            const button = document.createElement('button'); button.type = 'button'; button.className = 'kt-btn kt-btn-outline kt-btn-sm'; button.textContent = t('Apply');
            const existing = current.draft[field[0].toLowerCase() + field.slice(1)]; button.disabled = !context.canAi || !current.canEdit || (existing != null && existing !== '') || value == null;
            button.onclick = () => guarded(() => applyAi(field)); row.append(button); $('ai-result').append(row);
        });
    }
    async function loadAi() {
        if (!current) return;
        aiSelected = null; $('ai-summary').textContent = t('NoData'); $('ai-result').replaceChildren();
        $('ai-run').disabled = !context.canAi || !current.canEdit || !context.canEdit || !current.photos.length;
        $('ai-refresh').disabled = !context.canAiLog && !context.canAi;
        $('ai-retry').disabled = true; $('ai-apply-all').disabled = true;
        if (context.canAi) {
            const providers = await api('AiProviders'); const chosen = $('ai-provider').value; $('ai-provider').replaceChildren();
            providers.forEach(x => { const o = new Option(x.name + ' · ' + x.model + (x.eligible ? '' : ' · ' + t('AiUnavailable')), x.code); o.disabled = !x.eligible; $('ai-provider').add(o); });
            const eligible = providers.filter(x => x.eligible); $('ai-provider').value = eligible.some(x => x.code === chosen) ? chosen : eligible[0]?.code || '';
            if (!eligible.length) { $('ai-run').disabled = true; $('ai-summary').textContent = t('AiNoProvider'); }
            const key = sessionStorage.getItem(requestKey());
            if (key) { try { renderAi(await api('AiStatus/' + key)); } catch (e) { if (e.code !== 'NotFound') throw e; } }
        }
        if (context.canAiLog) await loadAiHistory();
    }
    async function loadAiHistory() {
        const values = await api('AiHistory/' + current.draft.id + '?page=' + aiHistoryPage);
        const body = $('ai-history').querySelector('tbody'); body.replaceChildren();
        values.rows.forEach(e => {
            const row = document.createElement('tr');
            [asDate(e.startedAt).toLocaleString(), e.provider + ' · ' + e.model, t('Ai' + e.status), e.usageAvailable ? `${e.inputTokens} / ${e.outputTokens} / ${e.cachedInputTokens}` : t('AiUnknown'), e.costUsd == null ? t('AiUnknown') : Number(e.costUsd).toFixed(8), (e.durationMs / 1000).toFixed(1)].forEach(x => { const cell = document.createElement('td'); cell.textContent = x; row.append(cell); });
            const cell = document.createElement('td'); const button = document.createElement('button'); button.type = 'button'; button.className = 'kt-btn kt-btn-outline kt-btn-sm'; button.textContent = t('More'); button.onclick = () => renderAi(e); cell.append(button); row.append(cell); body.append(row);
        });
        $('ai-history-count').textContent = `${aiHistoryPage} / ${Math.max(1, Math.ceil(values.total / 20))} · ${values.total}`;
        $('ai-history-prev').disabled = aiHistoryPage <= 1; $('ai-history-next').disabled = aiHistoryPage * 20 >= values.total;
        if (!aiSelected && values.rows.length) renderAi(values.rows[0]);
    }
    async function runAi(retry = false) {
        if (!current || !context.canAi) return;
        const retryOfId = retry ? aiSelected?.id : null;
        const chosenProvider = $('ai-provider').value;
        if (aiSelected?.status === 'Running') { await refreshAi(); if (aiSelected?.status === 'Running') return; }
        await saveCurrent();
        const requestId = crypto.randomUUID(); sessionStorage.setItem(requestKey(), requestId);
        const started = Date.now(); let stage = 'Preparing', polling = false;
        const update = () => window.GTecLoading.update({ title: t('AiTitle'), message: t('Ai' + stage) + ' · ' + ((Date.now() - started) / 1000).toFixed(1) + ' ' + t('AiDuration') });
        window.GTecLoading.show({ title: t('AiTitle'), message: t('AiPreparing') });
        const elapsed = setInterval(update, 1000);
        const poll = setInterval(async () => { if (polling) return; polling = true; try { const e = await api('AiStatus/' + requestId); stage = e.stage; update(); } catch (_) { } finally { polling = false; } }, 2000);
        try { const e = await api('AiStart/' + current.draft.id, { version: current.version, provider: chosenProvider, clientRequestId: requestId, retryOfId }); renderAi(e); if (context.canAiLog) await loadAiHistory(); }
        finally { clearInterval(elapsed); clearInterval(poll); window.GTecLoading.hide(); }
    }
    async function refreshAi() {
        const key = sessionStorage.getItem(requestKey());
        if (key && context.canAi) renderAi(await api('AiStatus/' + key));
        if (context.canAiLog) await loadAiHistory();
    }
    async function applyAi(field) {
        if (!aiSelected || !current) return;
        const selectedExecution = aiSelected;
        const itemId = $('ai-item')?.value ? Number($('ai-item').value) : null;
        const result = await api('AiApply/' + selectedExecution.id, { version: current.version, field, itemId });
        await loadContext(); await loadDraft(current.draft.id, false); renderAi(selectedExecution);
        notice(result.applied.length ? t('AiApplied') + ': ' + result.applied.map(x => ({ ItemId: t('Item'), Quantity: t('Quantity'), UnitId: t('Unit'), Specification: t('Specification'), Note: t('Note') }[x] || x)).join(', ') : t('AiNoFields'), 'success');
    }
    async function applyReusable(input, resetQuantity = true) {
        const d = current.draft;
        const copy = { itemId: input.itemId ?? null, unitId: input.unitId ?? null, specification: input.specification ?? null,
            note: input.note ?? null, warehouseId: input.warehouseId ?? null, warehouseLocationId: input.warehouseLocationId ?? null, binId: input.binId ?? null,
            responsibleUserId: d.responsibleUserId, locationCardId: d.locationCardId, quantity: resetQuantity ? null : d.quantity };
        await api('Save/' + id, { version: context.version, changes: [{ id: d.id, version: current.version, input: copy }] });
        await loadContext(); await loadDraft(d.id, false);
    }
    async function createEmpty() {
        const result = await api('NewDraft/' + id, { version: context.version }); await loadContext(); await loadDraft(result.draftId); return result;
    }
    async function gps() {
        if (!navigator.geolocation) return null;
        return new Promise(resolve => navigator.geolocation.getCurrentPosition(p => resolve({ latitude: p.coords.latitude.toFixed(7), longitude: p.coords.longitude.toFixed(7), accuracy: p.coords.accuracy.toFixed(3) }), () => resolve(null), { timeout: 4000, maximumAge: 0, enableHighAccuracy: false }));
    }
    function clearPending() { if (pendingUrl) URL.revokeObjectURL(pendingUrl); pendingUrl = null; pending = null; show('upload-preview', false); $('pending-photo').removeAttribute('src'); }
    let filePurpose = 'ItemPhoto', append = false;
    function chooseFile(purpose, album = false, toDraft = false) {
        if (pending) { notice(t('PhotoRetained'), 'warning'); return; }
        if (!navigator.onLine) { notice(t('OnlineOnly'), 'error'); return; }
        if (!context?.canEdit || (toDraft && !current?.canEdit)) return;
        filePurpose = purpose; append = toDraft; (album ? $('album-file') : $('photo-file')).click();
    }
    async function acceptFile(file) {
        if (!file) return;
        if (file.size > 20 * 1024 * 1024 || !/\.(jpe?g|png)$/i.test(file.name)) { notice(t('PhotoLimit'), 'error'); return; }
        // Original File is retained; only an object URL is made for preview.
        const capturedAt = new Date().toISOString(); const position = await gps(); if (!position) notice(t('GpsUnavailable'), 'warning');
        pending = { file, position, capturedAt, clientUploadId: crypto.randomUUID(), photoType: filePurpose,
            draftId: append ? current.draft.id : null, draftVersion: append ? current.version : null, sessionVersion: context.version };
        pendingUrl = URL.createObjectURL(file); $('pending-photo').src = pendingUrl; show('upload-preview', true); go(1);
        try { await uploadPending(); } catch (e) { notice(t('UploadFailed') + '\n' + e.message, 'error'); }
    }
    async function previewBlob(file) {
        // Same canvas approach as existing opening-photo-capture prepareBlob; output is a separate derivative.
        const url = URL.createObjectURL(file);
        try {
            const image = new Image(); image.src = url; await image.decode();
            const ratio = Math.min(1, 640 / Math.max(image.naturalWidth, image.naturalHeight));
            const canvas = document.createElement('canvas'); canvas.width = Math.max(1, Math.round(image.naturalWidth * ratio)); canvas.height = Math.max(1, Math.round(image.naturalHeight * ratio));
            const ctx = canvas.getContext('2d'); if (!ctx) return null;
            ctx.fillStyle = '#ffffff'; ctx.fillRect(0, 0, canvas.width, canvas.height); ctx.drawImage(image, 0, 0, canvas.width, canvas.height);
            const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.8)); return blob && blob.size <= 1024 * 1024 ? blob : null;
        } catch (_) { return null; } finally { URL.revokeObjectURL(url); }
    }
    async function uploadPending() {
        if (!pending) return; const p = pending, form = new FormData();
        ['clientUploadId', 'photoType', 'capturedAt', 'sessionVersion'].forEach(k => form.set(k, p[k]));
        if (p.draftId) { form.set('draftId', p.draftId); form.set('draftVersion', p.draftVersion); }
        if (p.position) Object.entries(p.position).forEach(([k, v]) => form.set(k, v));
        form.set('file', p.file);
        const thumbnail = await previewBlob(p.file); if (thumbnail) form.set('preview', thumbnail, 'preview.jpg');
        let result;
        try { result = await api('Upload/' + id, form); }
        catch (e) { notice(t('UploadFailed') + '\n' + e.message, 'error'); if (e.code === 'Concurrency') show('mobile-conflict', true); return; }
        await loadContext();
        if (p.photoType === 'LocationCard') {
            const card = await api('LocationCard/' + id, { version: context.version, photoId: result.photoId, startSequence: context.session.nextCaptureOrder, segmentOrder: context.nextSegment, note: null });
            await loadContext();
            const s = context.session;
            await api('Defaults/' + id, { version: context.version, locationSource: s.primaryLocationSourceType === 'None' || s.primaryLocationSourceType === 'LocationCard' ? 'LocationCard' : s.primaryLocationSourceType,
                locationId: s.primaryWarehouseLocationId, locationCardId: card.cardId, note: s.primaryLocationNote, binId: s.currentBinId, locked: s.isLocationLocked, confirmReplace: true });
            await loadContext(); clearPending(); notice(t('LocationCard'), 'success'); go(1); return;
        }
        await loadDraft(result.draftId, !continuous || p.draftId != null);
        if (sameItem && continuous && !p.draftId) {
            const d = current.draft; await applyReusable({ ...d, ...sameItem }, false);
        }
        clearPending(); notice(t('Created'), 'success');
        if (continuous && !p.draftId) {
            continuousCount++; $('continuous-count').textContent = continuousCount;
            const img = document.createElement('img'); img.src = base + 'Image/' + result.photoId + '?preview=true'; img.alt = t('Photo'); img.style.cssText = 'width:64px;height:64px;object-fit:cover'; img.className = 'rounded-lg';
            $('recent-photos').prepend(img); while ($('recent-photos').children.length > 6) $('recent-photos').lastElementChild.remove(); go(1);
        }
    }
    function desiredDefaults() {
        const s = context.session, loc = num('default-location'), note = $('default-note').value.trim();
        return { version: context.version, locationSource: loc ? 'FormalLocation' : note ? 'Note' : s.activeLocationCardId ? 'LocationCard' : 'None',
            locationId: loc, locationCardId: s.activeLocationCardId || null, note: loc ? null : note || null,
            binId: num('default-bin'), locked: $('location-locked').checked, confirmReplace: false };
    }
    async function saveDefaults() {
        const input = desiredDefaults(), s = context.session;
        const changed = input.locationSource !== s.primaryLocationSourceType || input.locationId !== s.primaryWarehouseLocationId || input.note !== s.primaryLocationNote;
        if (changed && (s.primaryLocationSourceType !== 'None' || s.isLocationLocked)) {
            desiredLocation = input;
            $('location-comparison').textContent = context.locationName + ' → ' + ($('default-location-name').value || input.note || t('Unspecified'));
            $('location-exception').disabled = !current?.canEdit; modal('location-modal').show(); return;
        }
        await api('Defaults/' + id, input); await loadContext(); go(1);
    }
    async function loadPicker() {
        if (!picker) return;
        const bins = picker.kind === 'bins' ? num(picker.target === 'batch-bin' ? 'batch-location' : picker.target === 'draft-bin' ? 'draft-location' : 'default-location') : null;
        if (picker.kind === 'bins' && !bins) { notice(t('SelectLocation'), 'warning'); return; }
        const rows = await api('Lookup/' + picker.kind + '?q=' + encodeURIComponent($('picker-search').value) + '&locationId=' + (bins || ''));
        const body = $('picker-rows'); body.replaceChildren();
        rows.forEach(row => {
            const tr = document.createElement('tr'); tr.innerHTML = '<td>' + escape(row.code) + '</td><td>' + escape(row.name) + (row.warehouseName ? '<div class="text-xs">' + escape(row.warehouseName) + '</div>' : '') + '</td><td></td>';
            const b = document.createElement('button'); b.className = 'kt-btn kt-btn-sm kt-btn-outline'; b.type = 'button'; b.textContent = t('Select');
            b.onclick = () => guarded(async () => { const target = picker.target; setPicked(target, row);
                if (target.endsWith('location')) setPicked(target.replace('location', 'bin'), null);
                if (target === 'item') { $('unit').value = row.unitId; if (!$('specification').value) $('specification').value = row.specification || ''; $('item-info').textContent = t('CurrentStock') + ': ' + row.currentStock + ' · ' + t('RecentReceipt') + ': ' + (row.recentReceiptTime || '—'); }
                if (target === 'batch-item') { $('batch-unit').value = row.unitId; $('batch-specification').value = row.specification || ''; }
                drawer('capture-picker').hide(); if (keepBatch) { keepBatch = false; setTimeout(() => drawer('batch-drawer').show(), 250); }
                if (target === 'default-bin') await saveDefaults();
            }); tr.lastElementChild.append(b); body.append(tr);
        });
    }
    function openPicker(kind, target) {
        picker = { kind, target }; $('picker-search').value = ''; keepBatch = target.startsWith('batch-');
        if (keepBatch) drawer('batch-drawer').hide();
        setTimeout(() => drawer('capture-picker').show(), keepBatch ? 250 : 0); return loadPicker();
    }
    async function applyScan(value) {
        const kind = scanTarget.kind, locationId = kind === 'bins' ? num(scanTarget.target === 'draft-bin' ? 'draft-location' : 'default-location') : null;
        const rows = await api('Lookup/' + kind + '?exact=true&q=' + encodeURIComponent(value.trim()) + '&locationId=' + (locationId || ''));
        if (rows.length !== 1) throw new Error(kind === 'bins' ? t('BinMismatch') : t('ScanNotFound'));
        const row = rows[0]; if (kind === 'bins' && row.status === 'Retired') throw new Error(t('BinRetired')); if (kind === 'bins' && (!row.isActive || row.status !== 'Active')) throw new Error(t('BinInactive')); if (kind === 'bins' && row.locationId !== locationId) throw new Error(t('BinCurrentLocationMismatch').replace('{0}', row.code).replace('{1}', row.locationCode || '—')); setPicked(scanTarget.target, row);
        if (kind === 'items') { $('unit').value = row.unitId; $('specification').value = row.specification || ''; $('item-info').textContent = t('CurrentStock') + ': ' + row.currentStock; }
        if (kind === 'locations') { setPicked(scanTarget.target.replace('location', 'bin'), null); }
        stopScan(); modal('scanner-modal').hide();
        if (scanTarget.target === 'default-location') await saveDefaults();
        if (scanTarget.target === 'default-bin') { await api('Defaults/' + id, desiredDefaults()); await loadContext(); }
    }
    function stopScan() { scanControls?.stop(); scanControls = null; const stream = $('scanner-video').srcObject; stream?.getTracks?.().forEach(x => x.stop()); $('scanner-video').srcObject = null; }
    function openScan(kind, target) { scanTarget = { kind, target }; $('scan-value').value = ''; modal('scanner-modal').show(); }
    async function startScan() {
        if (scanOpening) return; scanOpening = true; stopScan();
        try {
            const reader = new ZXingBrowser.BrowserMultiFormatReader(); let matched = false;
            scanControls = await reader.decodeFromVideoDevice(undefined, $('scanner-video'), (result, _, controls) => {
                if (result && !matched) { matched = true; controls.stop(); $('scan-value').value = result.getText(); guarded(() => applyScan(result.getText())); }
            });
            if (matched) stopScan();
        } catch (_) { notice(t('ScannerUnavailable'), 'warning'); }
        finally { scanOpening = false; }
    }
    modal('scanner-modal').on('hidden', stopScan);
    drawer('capture-picker').on('hidden', () => { if (keepBatch) { keepBatch = false; setTimeout(() => drawer('batch-drawer').show(), 250); } });
    function confirmAction(key, reason = true) { $('action-summary').textContent = t(key); $('action-reason').value = ''; $('action-reason').required = reason; show('action-reason', reason); modal('action-modal').show(); }
    async function loadList() {
        const value = await api('Drafts/' + id + '?page=' + page + '&status=' + encodeURIComponent($('draft-filter').value) + '&sort=' + $('draft-sort').value + '&pageSize=' + ($('draft-sort').value === 'manual' ? 500 : 50) + '&q=' + encodeURIComponent($('draft-search').value));
        listRows = value.rows; const list = $('draft-rows'); list.replaceChildren();
        const manual = $('draft-sort').value === 'manual' && !$('draft-search').value && !$('draft-filter').value && value.total <= 500;
        $('save-sort').disabled = !manual || !context.canEdit;
        listRows.forEach(row => {
            const card = document.createElement('div'); card.className = 'kt-card'; card.dataset.id = row.id;
            const body = document.createElement('div'); body.className = 'kt-card-content p-3 flex items-center gap-3';
            if (row.canEdit && context.canEdit) { const cb = document.createElement('input'); cb.type = 'checkbox'; cb.className = 'kt-checkbox'; cb.checked = selected.has(row.id); cb.setAttribute('aria-label', t('Select')); cb.onchange = () => cb.checked ? selected.add(row.id) : selected.delete(row.id); body.append(cb); }
            if (row.photoId) { const img = document.createElement('img'); img.src = base + 'Image/' + row.photoId + '?preview=true'; img.loading = 'lazy'; img.alt = t('Photo'); img.className = 'rounded-lg object-cover'; img.style.cssText = 'width:64px;height:64px'; body.append(img); }
            const info = document.createElement('button'); info.className = 'text-start grow'; info.type = 'button'; info.innerHTML = '<strong>' + escape([row.itemCode, row.itemName].filter(Boolean).join(' · ') || t('Unspecified')) + '</strong><div>' + escape([row.quantity, row.unitName, row.locationCode, row.binCode || t('Loose')].filter(x => x != null).join(' · ')) + '</div><span class="kt-badge kt-badge-outline">' + escape(row.status) + '</span><div class="text-xs text-secondary-foreground">' + escape(asDate(row.capturedAt).toLocaleString()) + '</div>'; info.onclick = () => guarded(() => loadDraft(row.id)); body.append(info);
            if (manual && row.canEdit) {
                card.draggable = true; card.ondragstart = () => dragged = card; card.ondragover = e => e.preventDefault();
                card.ondrop = e => { e.preventDefault(); if (dragged && dragged !== card) list.insertBefore(dragged, card); };
                ['Up', 'Down'].forEach(k => { const b = document.createElement('button'); b.className = 'kt-btn kt-btn-outline kt-btn-icon'; b.type = 'button'; b.title = t(k); b.setAttribute('aria-label', t(k)); b.textContent = k === 'Up' ? '↑' : '↓'; b.onclick = () => { if (k === 'Up' && card.previousElementSibling) list.insertBefore(card, card.previousElementSibling); else if (k === 'Down' && card.nextElementSibling) list.insertBefore(card.nextElementSibling, card); }; body.append(b); });
            }
            card.append(body); list.append(card);
        });
        if (!listRows.length) { const p = document.createElement('p'); p.textContent = t('NoData'); list.append(p); }
        $('list-prev').disabled = page <= 1; $('list-more').disabled = page * value.pageSize >= value.total;
        show('mobile-wizard', false); show('draft-list', true);
    }
    async function applyBatch() {
        const ids = [...selected]; if (!ids.length) throw new Error(t('SelectAtLeastOne'));
        const changes = [];
        for (const draftId of ids) {
            const detail = await api('Draft/' + draftId), d = detail.draft;
            if (!detail.canEdit || d.sessionId !== id) throw new Error(t('ReadOnly'));
            const input = { itemId: d.itemId, warehouseId: d.warehouseId, warehouseLocationId: d.warehouseLocationId, binId: d.binId,
                quantity: d.quantity, unitId: d.unitId, specification: d.specification, note: d.note, responsibleUserId: d.responsibleUserId, locationCardId: d.locationCardId };
            [['batch-item','itemId'],['batch-location','warehouseLocationId'],['batch-bin','binId'],['batch-responsible','responsibleUserId'],['batch-note','note'],['batch-specification','specification'],['batch-unit','unitId']].forEach(([field, prop]) => {
                if ($('apply-' + field).checked) input[prop] = ['itemId','warehouseLocationId','binId','unitId'].includes(prop) ? num(field) : $(field).value || null;
            });
            if ($('apply-batch-location').checked) { input.warehouseId = picked.get('batch-location')?.warehouseId || null; if (!$('apply-batch-bin').checked) input.binId = null; }
            changes.push({ id: draftId, version: detail.version, input });
        }
        await api('Save/' + id, { version: context.version, changes }); selected.clear(); drawer('batch-drawer').hide(); await loadContext(); await loadList(); notice(t('Saved'), 'success');
    }
    const bind = (name, action) => $(name).addEventListener('click', () => guarded(action));
    root.querySelectorAll('[data-step]').forEach(b => b.onclick = () => guarded(async () => { const step = Number(b.dataset.step); if (step >= 3 && current?.canEdit) await saveCurrent(); go(step); }));
    document.querySelectorAll('[data-pick]').forEach(b => b.onclick = () => guarded(() => openPicker(b.dataset.pick, b.dataset.target)));
    document.querySelectorAll('[data-clear]').forEach(b => b.onclick = () => { if (!busy) { const target = b.dataset.clear; setPicked(target, null); if (target.endsWith('location')) setPicked(target.replace('location','bin'), null); } });
    let lookupTimer; $('picker-search').oninput = () => { clearTimeout(lookupTimer); lookupTimer = setTimeout(() => guarded(loadPicker), 250); };
    bind('normal-photo', () => chooseFile('ItemPhoto')); bind('album-photo', () => chooseFile('ItemPhoto', true));
    bind('card-camera', () => chooseFile('LocationCard')); bind('card-album', () => chooseFile('LocationCard', true));
    bind('append-photo', () => chooseFile('ItemPhoto', false, true));
    $('photo-file').onchange = e => { const file = e.target.files[0]; e.target.value = ''; guarded(() => acceptFile(file)); };
    $('album-file').onchange = $('photo-file').onchange;
    bind('retry-upload', uploadPending); bind('cancel-upload', async () => { clearPending(); notice(t('Cancel')); });
    bind('continuous-mode', async () => { continuous = true; sameItem = $('same-item').checked && current ? { itemId: current.draft.itemId, unitId: current.draft.unitId, specification: current.draft.specification } : null; show('end-continuous', true); notice(t('Continuous')); chooseFile('ItemPhoto'); });
    bind('end-continuous', async () => { if (pending) throw new Error(t('PhotoRetained')); continuous = false; show('end-continuous', false); page = 1; await loadList(); });
    $('default-note').addEventListener('input', () => { if ($('default-note').value.trim()) { setPicked('default-location', null); setPicked('default-bin', null); } });
    bind('new-empty', createEmpty); bind('save-defaults', saveDefaults); bind('skip-location', async () => go(1));
    bind('change-location', async () => go(0)); bind('change-bin', () => openPicker('bins','default-bin'));
    bind('save-draft', async () => { await saveCurrent(); go(3); }); bind('ai-next', async () => { await loadDraft(current.draft.id, false); go(4); }); bind('back-edit', async () => go(2));
    bind('ai-run', () => runAi());
    bind('ai-retry', () => runAi(true));
    bind('ai-refresh', refreshAi);
    bind('ai-apply-all', () => applyAi('All'));
    bind('ai-history-prev', async () => { aiHistoryPage = Math.max(1, aiHistoryPage - 1); await loadAiHistory(); });
    bind('ai-history-next', async () => { aiHistoryPage++; await loadAiHistory(); });
    bind('finish-draft', async () => { await saveCurrent(); previous = payload(); if (['Draft','AiCompleted'].includes(current.draft.statusCode)) await api('DraftState/' + current.draft.id, { version: current.version, target: 'PendingReview', reason: null }); await loadContext(); current = null; go(1); });
    bind('copy-previous', async () => { if (!previous) throw new Error(t('MissingPrevious')); await applyReusable(previous); });
    bind('copy-draft', async () => { const source = structuredClone(current.draft); await createEmpty(); await applyReusable(source); go(2); });
    bind('quick-repeat', async () => { const source = structuredClone(current.draft); await createEmpty(); source.note = null; await applyReusable(source); go(2); });
    ['scan-location','bin-scan','item-scan','item-scan-new'].forEach(name => bind(name, async () => {
        if (name === 'item-scan-new' && !current) await createEmpty();
        openScan(name === 'scan-location' ? 'locations' : name === 'bin-scan' ? 'bins' : 'items', name === 'scan-location' ? 'default-location' : name === 'bin-scan' ? 'default-bin' : 'item');
    }));
    bind('start-scan', startScan); bind('resolve-scan', () => applyScan($('scan-value').value));
    bind('location-replace', async () => { modal('location-modal').hide(); await api('Defaults/' + id, { ...desiredLocation, confirmReplace: true }); await loadContext(); go(1); });
    bind('location-exception', async () => { if (!current?.canEdit) throw new Error(t('ReadOnly')); const input = { ...current.draft, warehouseId: picked.get('default-location')?.warehouseId || null, warehouseLocationId: desiredLocation.locationId, binId: desiredLocation.binId, note: desiredLocation.note || current.draft.note };
        await api('Save/' + id, { version: context.version, changes: [{ id: current.draft.id, version: current.version, input }] }); modal('location-modal').hide(); await loadContext(); await loadDraft(current.draft.id); });
    bind('location-new', async () => { if (pending) throw new Error(t('PhotoRetained')); modal('location-modal').hide(); const form = document.createElement('form'); form.method = 'post'; form.action = base + 'Create'; const field = document.createElement('input'); field.type = 'hidden'; field.name = '__RequestVerificationToken'; field.value = token; form.append(field); [['locationId', desiredLocation.locationId], ['locationNote', desiredLocation.note]].forEach(([name, value]) => { if (value) { const input = document.createElement('input'); input.type = 'hidden'; input.name = name; input.value = value; form.append(input); } }); document.body.append(form); form.submit(); });
    bind('rename-session', async () => { await api('Rename/' + id, { version: context.version, name: $('session-name').value, regenerate: false }); await loadContext(); });
    bind('regenerate-name', async () => { await api('Rename/' + id, { version: context.version, regenerate: true }); await loadContext(); $('session-name').value = context.session.name; });
    const leave = () => { if (pending) throw new Error(t('PhotoRetained')); location.href = base; };
    bind('pause-session', async () => leave());
    ['pending-session','finish-session'].forEach(name => bind(name, async () => {
        if (pending) throw new Error(t('PhotoRetained'));
        if (current?.canEdit) await saveCurrent();
        if (context.session.statusCode === 'Collecting') await api('State/' + id, { version: context.version, target: 'PendingReview', reason: null });
        leave();
    }));
    ['exclude-draft','delete-draft','restore-draft'].forEach(name => bind(name, async () => {
        const target = name === 'exclude-draft' ? 'Excluded' : name === 'delete-draft' ? 'Deleted' : 'Restore';
        nextAction = async () => { if (!$('action-reason').value.trim()) throw new Error(t('Reason')); await api('DraftState/' + current.draft.id, { version: current.version, target, reason: $('action-reason').value }); await loadContext(); await loadDraft(current.draft.id); };
        confirmAction(name === 'exclude-draft' ? 'Exclude' : name === 'delete-draft' ? 'Delete' : 'Restore');
    }));
    bind('action-confirm', async () => { if ($('action-reason').required && !$('action-reason').value.trim()) throw new Error(t('Reason')); await nextAction?.(); modal('action-modal').hide(); });
    bind('receive-draft', async () => { if (current.canEdit) await saveCurrent(); $('receive-warnings').textContent = ''; show('receive-warnings', false); $('receive-accept').checked = false; $('serial-number').value = ''; modal('receive-modal').show(); });
    bind('receive-confirm', async () => {
        if (!$('receipt-source').reportValidity() || !$('receive-date').reportValidity()) return;
        try {
            const r = await api('Receive/' + current.draft.id, { version: current.version, receiptSource: $('receipt-source').value, receiveDate: $('receive-date').value + 'T00:00:00',
                serialNumber: $('serial-number').value || null, acceptWarnings: $('receive-accept').checked });
            modal('receive-modal').hide(); await loadContext(); await loadDraft(r.draftId, false); go(4);
            $('receipt-summary').textContent = t('ReceiveSuccess') + ' · ' + r.receiptCode + ' · ' + r.itemCode + ' · ' + r.quantity + ' · ' + r.locationCode;
            $('receipt-link').href = base + 'Receipt/' + r.draftId; show('receive-success', true); notice(t('ReceiveSuccess'), 'success');
        } catch (e) {
            $('receive-warnings').textContent = [e.message, ...(e.issues || []).map(x => x.message)].join('\n'); show('receive-warnings', true);
            if (e.code !== 'WarningConfirm') throw e;
        }
    });
    bind('receive-next', async () => { current = null; go(1); });
    bind('show-list', async () => { if (pending) throw new Error(t('PhotoRetained')); page = 1; await loadList(); }); bind('list-capture', async () => { current = null; go(1); });
    bind('refresh-list', async () => { page = 1; selected.clear(); await loadList(); }); bind('list-prev', async () => { page--; await loadList(); }); bind('list-more', async () => { page++; await loadList(); });
    bind('batch-open', async () => { if (!selected.size) throw new Error(t('SelectAtLeastOne')); drawer('batch-drawer').show(); }); bind('batch-apply', applyBatch);
    bind('save-sort', async () => { const rows = [...$('draft-rows').children].map(el => listRows.find(x => x.id === Number(el.dataset.id))).filter(x => x?.canEdit).map(x => ({ id: x.id, version: x.version })); await api('Sort/' + id, { version: context.version, rows }); await loadContext(); await loadList(); notice(t('Saved'), 'success'); });
    bind('reload-context', async () => { await loadContext(); if (pending) { pending.sessionVersion = context.version; if (pending.draftId) { await loadDraft(pending.draftId, false); pending.draftVersion = current.version; } } else if (current) await loadDraft(current.draft.id); show('mobile-conflict', false); });
    window.addEventListener('offline', () => notice(t('OnlineOnly'), 'warning'));
    window.addEventListener('pagehide', stopScan);
    window.addEventListener('beforeunload', e => { if (pending) { e.preventDefault(); e.returnValue = ''; } });
    guarded(async () => {
        await loadContext(); const units = await api('Lookup/units');
        ['unit','batch-unit'].forEach(name => { $(name).replaceChildren(new Option(t('Unspecified'), '')); units.forEach(x => $(name).append(new Option(x.code + ' · ' + x.name, x.id))); });
        const sources = await api('Lookup/sources'); sources.forEach(x => $('receipt-source').append(new Option(x.name, x.id))); if (sources.some(x => x.id === 'GENERAL')) $('receipt-source').value = 'GENERAL';
        $('receive-date').value = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);
        if (!context.canEdit) { page = 1; await loadList(); } else go(context.session.primaryLocationSourceType === 'None' ? 0 : 1);
    });
})();
