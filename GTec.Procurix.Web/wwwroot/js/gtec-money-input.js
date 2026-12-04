(() => {
    'use strict';

    const selector = '[data-gtec-money]';

    const parse = value => {
        const raw = String(value ?? '').replace(/,/g, '').trim();
        if (!raw) return null;
        const number = Number(raw);
        return Number.isFinite(number) ? number : null;
    };

    const decimals = input => {
        const raw = Number.parseInt(input?.dataset?.gtecMoneyDecimals || '2', 10);
        return Number.isFinite(raw) && raw >= 0 ? raw : 2;
    };

    const formatValue = (value, maximumFractionDigits = 2) => {
        const number = typeof value === 'number' ? value : parse(value);
        if (number === null || !Number.isFinite(number)) return '';
        return number.toLocaleString('zh-TW', {
            minimumFractionDigits: 0,
            maximumFractionDigits
        });
    };


    const formatTyping = input => {
        if (!(input instanceof HTMLInputElement) || input.readOnly || input.disabled) return;

        const scale = decimals(input);
        const source = String(input.value ?? '').replace(/,/g, '');
        if (!source) return;

        const negative = source.trimStart().startsWith('-');
        const cleaned = source.replace(/[^0-9.]/g, '');
        const dot = cleaned.indexOf('.');
        let integer = dot >= 0 ? cleaned.slice(0, dot) : cleaned;
        let fraction = dot >= 0 ? cleaned.slice(dot + 1).replace(/\./g, '') : '';
        if (scale >= 0) fraction = fraction.slice(0, scale);
        integer = integer.replace(/^0+(?=\d)/, '') || '0';
        const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
        input.value = `${negative ? '-' : ''}${grouped}${dot >= 0 && scale > 0 ? `.${fraction}` : ''}`;
    };

    const formatElement = input => {
        if (!(input instanceof HTMLInputElement)) return;
        if (String(input.value ?? '').trim() === '') return;
        input.value = formatValue(input.value, decimals(input));
    };

    const stripElement = input => {
        if (!(input instanceof HTMLInputElement)) return;
        input.value = String(input.value ?? '').replace(/,/g, '');
    };

    document.addEventListener('input', event => {
        const input = event.target instanceof Element ? event.target.closest(selector) : null;
        if (input) formatTyping(input);
    });

    document.addEventListener('focusout', event => {
        const input = event.target instanceof Element ? event.target.closest(selector) : null;
        if (input) formatElement(input);
    }, true);

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll(selector).forEach(formatElement);
    });

    document.addEventListener('submit', event => {
        const form = event.target instanceof HTMLFormElement ? event.target : null;
        if (!form) return;
        form.querySelectorAll(selector).forEach(stripElement);
    }, true);

    window.gtecMoney = { parse, formatValue, formatTyping, formatElement, stripElement };
})();
