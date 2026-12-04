// BIN code formatting remains in WarehouseBinService; only constrain numeric input here.
(() => {
    const input = document.getElementById('bin-search-number');
    if (input) {
        input.addEventListener('input', () => {
            input.value = input.value.replace(/[^0-9]/g, '');
        });
    }
    const filters = document.getElementById('location-filter-form');
    if (filters) {
        filters.addEventListener('submit', () => {
            filters.elements.namedItem('q').value = document.querySelector('#foundation-search input[name="q"]').value;
        });
    }
})();
