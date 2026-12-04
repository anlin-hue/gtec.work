(() => {
    const back = document.getElementById('pwa-header-back');
    const navigationApi = window.navigation;

    function safePrevious(value) {
        if (!value) return null;
        const url = new URL(value, location.href);
        const authRoute = /^\/(?:Identity|Account|Auth)(?:\/|$)/i.test(url.pathname) ||
            /\/(?:login|logout|sign-in|sign-out)(?:\/|$)/i.test(url.pathname);
        return url.origin === location.origin && !authRoute && url.href !== location.href ? url : null;
    }

    back?.addEventListener('click', event => {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        if (navigationApi?.currentEntry) {
            const previous = navigationApi.entries()[navigationApi.currentEntry.index - 1];
            if (safePrevious(previous?.url)) {
                event.preventDefault();
                navigationApi.traverseTo(previous.key).finished.catch(() => location.assign(back.href));
            }
            return;
        }
        const referrer = safePrevious(document.referrer);
        if (referrer) {
            event.preventDefault();
            location.replace(referrer.href);
        }
    });

    document.querySelectorAll('[data-pwa-submit-on-change]').forEach(select => {
        const initialValue = select.value;
        select.form.addEventListener('formdata', event => {
            if (select.value === 'all') event.formData.delete(select.name);
        });
        select.addEventListener('change', () => {
            if (select.value !== initialValue) select.form.requestSubmit();
        });
    });

    const top = document.getElementById('pwa-go-to-top');
    const content = document.getElementById('content');
    const container = document.getElementById('contentContainer');
    const footer = document.getElementById('pwa_footer');
    const actions = document.getElementById('material-detail-actions');
    if (!top || !content || !container || !footer) return;

    function update() {
        top.hidden = content.scrollTop < 280;
    }
    function measureLayout() {
        top.style.setProperty('--pwa-footer-height', (footer.offsetHeight + (actions?.offsetHeight ?? 0)) + 'px');
        content.classList.toggle('pwa-scroll-top-rail', content.scrollHeight - content.clientHeight >= 280);
        update();
    }

    const size = new ResizeObserver(measureLayout);
    function observeLayout() {
        size.observe(footer);
        if (actions) size.observe(actions);
        size.observe(content);
        size.observe(container);
        measureLayout();
    }
    content.addEventListener('scroll', update, { passive: true });
    top.addEventListener('click', () => content.scrollTo({
        top: 0,
        behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth'
    }));
    window.addEventListener('pagehide', () => size.disconnect());
    window.addEventListener('pageshow', observeLayout);
    observeLayout();
})();
