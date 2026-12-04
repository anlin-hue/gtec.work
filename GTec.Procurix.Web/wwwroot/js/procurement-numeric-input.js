(() => {
    'use strict';

    const selector = '[data-procurement-numeric]';

    const sanitize = input => {
        if (!(input instanceof HTMLInputElement)) return;

        const mode = (input.dataset.procurementNumeric || 'decimal').toLowerCase();
        const scaleValue = Number.parseInt(input.dataset.procurementNumericScale || '', 10);
        const scale = Number.isFinite(scaleValue) && scaleValue >= 0 ? scaleValue : null;
        const original = String(input.value ?? '');

        if (mode === 'integer') {
            input.value = original.replace(/[^0-9]/g, '');
            return;
        }

        let value = original.replace(/[^0-9.]/g, '');
        const dotIndex = value.indexOf('.');
        if (dotIndex >= 0) {
            const integer = value.slice(0, dotIndex);
            let decimal = value.slice(dotIndex + 1).replace(/\./g, '');
            if (scale !== null) decimal = decimal.slice(0, scale);
            value = `${integer}.${decimal}`;
        }

        input.value = value;
    };

    // Capture phase runs before page-level / inline input handlers.
    // This lets existing amount-formatting logic keep its thousands separators
    // while invalid characters are removed first.
    document.addEventListener('input', event => {
        const input = event.target instanceof Element ? event.target.closest(selector) : null;
        if (!input) return;
        sanitize(input);
    }, true);
})();
