(() => {
    const disposition = document.querySelector('#opening-disposition-modal');
    if (disposition) {
        for (const button of document.querySelectorAll('[data-opening-disposition]')) {
            button.addEventListener('click', () => {
                disposition.querySelector('[name="itemId"]').value = button.dataset.itemId;
                disposition.querySelector('[name="version"]').value = button.dataset.itemVersion;
                disposition.querySelector('[name="exclude"]').value = button.dataset.openingDisposition;
                disposition.querySelector('[name="reason"]').value = '';
                disposition.querySelector('h3').textContent = button.textContent.trim();
            });
        }
    }
    const root = document.querySelector('[data-opening-placement]');
    if (!root) return;

    const mode = root.querySelector('[data-placement-mode]');
    const bin = root.querySelector('#BinId');
    const location = root.querySelector('#LocationId');
    const binText = root.querySelector('#BinId_PickerText');
    const locationText = root.querySelector('#LocationId_PickerText');
    const binField = root.querySelector('[data-placement-bin]');
    const looseField = root.querySelector('[data-placement-loose]');
    const summary = root.querySelector('[data-placement-summary]');
    const error = root.querySelector('[data-placement-error]');
    let lookup;

    mode.addEventListener('change', () => {
        lookup?.abort();
        bin.value = binText.value = location.value = locationText.value = '';
        summary.textContent = error.textContent = '';
        const useBin = mode.value === 'bin';
        binField.hidden = !useBin;
        summary.hidden = !useBin;
        looseField.hidden = useBin;
    });

    bin.addEventListener('change', async () => {
        lookup?.abort();
        location.value = locationText.value = summary.textContent = error.textContent = '';
        if (!bin.value || mode.value !== 'bin') return;
        const request = new AbortController();
        lookup = request;
        try {
            const response = await fetch('/Inventory/SingleReceive/BinPlacement?id=' + encodeURIComponent(bin.value),
                { signal: request.signal });
            const placement = await response.json();
            if (request.signal.aborted) return;
            if (!response.ok) throw new Error(placement.message || '無法取得箱子的目前位置。');
            if (String(placement.warehouseId) !== root.dataset.warehouseId)
                throw new Error('此箱子目前不在批次倉庫，請重新選取。');
            location.value = placement.locationId;
            locationText.value = placement.locationName;
            summary.textContent = placement.warehouseName + ' / ' + placement.locationName;
        } catch (failure) {
            if (request.signal.aborted) return;
            bin.value = binText.value = '';
            error.textContent = failure.message || '無法取得箱子的目前位置。';
        }
    });
})();
