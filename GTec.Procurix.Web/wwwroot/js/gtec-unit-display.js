(function () {
    'use strict';

    const fallback = {
        'M': 'm', 'M2': 'm²', 'M3': 'm³',
        'CM': 'cm', 'CM2': 'cm²', 'CM3': 'cm³',
        'MM': 'mm', 'MM2': 'mm²', 'MM3': 'mm³',
        'KG': 'kg', 'G': 'g', 'T': 't', 'TON': 't', 'L': 'L'
    };
    let map = Object.assign({}, fallback);
    let readyPromise = null;

    function key(value) {
        return String(value == null ? '' : value).trim();
    }

    function format(value) {
        const raw = key(value);
        if (!raw) return '';
        return map[raw] || map[raw.toUpperCase()] || fallback[raw.toUpperCase()] || raw;
    }

    function apply(root) {
        const scope = root && root.querySelectorAll ? root : document;
        scope.querySelectorAll('[data-gtec-unit]').forEach(function (el) {
            const raw = el.getAttribute('data-gtec-unit') || el.textContent || '';
            const formatted = format(raw);
            if (formatted) el.textContent = formatted;
        });
    }

    function load() {
        if (readyPromise) return readyPromise;
        readyPromise = (async function () {
            try {
                // 648: reload on each page/refresh so culture changes and edits cannot reuse stale translations.
                const response = await fetch('/Masters/Units/DisplayMap', { cache: 'no-store', credentials: 'same-origin', headers: { 'X-Requested-With': 'XMLHttpRequest' } });
                if (response.ok) {
                    const dbMap = await response.json();
                    map = Object.assign({}, fallback, dbMap || {});
                }
            } catch (_) { /* fallback remains available */ }
            apply(document);
            return map;
        })();
        return readyPromise;
    }

    window.GTecUnitDisplay = { format: format, apply: apply, load: load, refresh: function () { readyPromise = null; return load(); } };

    function init() {
        apply(document);
        load();
        const observer = new MutationObserver(function (mutations) {
            mutations.forEach(function (m) {
                m.addedNodes.forEach(function (node) {
                    if (node.nodeType !== 1) return;
                    if (node.matches && node.matches('[data-gtec-unit]')) {
                        const raw = node.getAttribute('data-gtec-unit') || node.textContent || '';
                        node.textContent = format(raw);
                    }
                    apply(node);
                });
            });
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
