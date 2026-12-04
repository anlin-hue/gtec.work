(() => {
    const remarks = document.querySelectorAll('[data-opening-item-remark]');
    if (!remarks.length) return;

    const refreshers = new Map();
    const observer = new ResizeObserver(entries => {
        entries.forEach(({ target }) => refreshers.get(target)());
    });

    for (const remark of remarks) {
        const text = remark.querySelector('.opening-item-remark__text');
        const button = remark.querySelector('button');
        const refresh = () => {
            const collapsedHeight = parseFloat(getComputedStyle(text).lineHeight) * 2;
            const overflows = text.scrollHeight > Math.ceil(collapsedHeight);
            if (!overflows) setExpanded(false);
            button.hidden = !overflows;
        };
        const setExpanded = expanded => {
            text.toggleAttribute('data-collapsed', !expanded);
            button.setAttribute('aria-expanded', String(expanded));
            button.textContent = expanded ? '收合' : '展開';
        };
        button.addEventListener('click', () => setExpanded(button.getAttribute('aria-expanded') !== 'true'));
        refreshers.set(text, refresh);
        observer.observe(text);
        refresh();
    }

    document.fonts.ready.then(() => refreshers.forEach(refresh => refresh()));
})();
