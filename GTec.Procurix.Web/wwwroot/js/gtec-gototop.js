// One shared owner for the existing Template button. No widget-specific positioning.
(() => {
    'use strict';
    function init() {
        if (window.gtecGoToTopCollision) { window.gtecGoToTopCollision.refresh(); return; }
        const button = document.getElementById('back_to_top');
        if (!button) return;
        const marker = '[data-gtec-page-form-actions="true"]';
        const overlaySelector = '[data-kt-drawer="true"], [data-kt-modal="true"]';
        const overlays = new Set(), regions = new Set(), collisions = new Set();
        let intersection, resize, mutation, offset = 0, base = 0, height = 0, frame = 0, destroyed = false;
        const scrollTop = () => window.pageYOffset || document.documentElement.scrollTop || document.body.scrollTop || 0;
        function canScroll() {
            const d = document.documentElement, b = document.body;
            return Math.max(b.scrollHeight, b.offsetHeight, d.clientHeight, d.scrollHeight, d.offsetHeight) > window.innerHeight + 8;
        }
        function enabledOverlay(element) {
            if (!element?.matches(overlaySelector) || !element.isConnected) return false;
            return !element.hasAttribute('data-kt-drawer') || window.KTDrawer?.getInstance(element)?.isEnabled?.() !== false;
        }
        function visibility() {
            if (destroyed) return;
            for (const element of overlays) if (!enabledOverlay(element)) overlays.delete(element);
            button.classList.toggle('gtec-back-to-top-show', canScroll() && scrollTop() > 120);
            button.classList.toggle('gtec-gototop-suppressed', overlays.size > 0 || offset + base + height > window.innerHeight);
        }
        function position() {
            let next = 0;
            for (const element of collisions) {
                if (!element.isConnected || !regions.has(element)) continue;
                const rect = element.getBoundingClientRect(), style = getComputedStyle(element);
                if (style.display === 'none' || style.visibility === 'hidden' || rect.height <= 0) continue;
                // A bounded observation band is the Template button's NORMAL vertical region.
                // While an action crosses that band, this height-derived safety envelope stays
                // above its entire possible travel. No per-scroll geometry loop is necessary.
                next = Math.max(next, Math.ceil(rect.height + height + base));
            }
            offset = next;
            if (offset) button.style.setProperty('--gtec-gototop-collision-offset', offset + 'px');
            else button.style.removeProperty('--gtec-gototop-collision-offset');
            visibility();
        }
        function rebuild() {
            if (destroyed) return;
            const computed = getComputedStyle(button);
            base = Math.max(0, (parseFloat(computed.bottom) || 0) - offset);
            height = button.getBoundingClientRect().height;
            intersection?.disconnect(); collisions.clear();
            const top = Math.max(0, window.innerHeight - base - height);
            const currentObserver = new IntersectionObserver(entries => {
                if (destroyed || intersection !== currentObserver) return;
                for (const entry of entries) {
                    if (entry.isIntersecting && entry.intersectionRect.height > 0) collisions.add(entry.target);
                    else collisions.delete(entry.target);
                }
                position();
            }, { root: null, rootMargin: `-${top}px 0px -${base}px 0px`, threshold: [0, 0.001] });
            intersection = currentObserver;
            const found = new Set([...document.querySelectorAll(marker)].filter(e => !e.closest(overlaySelector)));
            for (const element of regions) if (!found.has(element)) { resize.unobserve(element); regions.delete(element); }
            for (const element of found) { regions.add(element); resize.observe(element); intersection.observe(element); }
            position();
        }
        function schedule() {
            if (!frame && !destroyed) frame = requestAnimationFrame(() => { frame = 0; rebuild(); });
        }
        function onOverlay(event) {
            const element = event.target;
            if (!element?.matches?.(overlaySelector)) return;
            if (event.type === 'hidden') { overlays.delete(element); schedule(); }
            else if (enabledOverlay(element) && !event.detail?.payload?.cancel) {
                overlays.add(element);
                // The same native mutable payload can be cancelled by a later event handler.
                queueMicrotask(() => {
                    if (!element.classList.contains('open') && !element.getAttribute('data-kt-drawer-open')) overlays.delete(element);
                    visibility();
                });
            }
            visibility();
        }
        function click() { window.scrollTo({ top: 0, behavior: 'smooth' }); }
        function destroy() {
            if (destroyed) return;
            destroyed = true; if (frame) cancelAnimationFrame(frame);
            intersection?.disconnect(); resize.disconnect(); mutation.disconnect();
            window.removeEventListener('scroll', visibility); window.removeEventListener('resize', schedule);
            window.removeEventListener('pagehide', leave); window.removeEventListener('pageshow', restore);
            for (const name of ['show', 'shown', 'hidden']) document.removeEventListener(name, onOverlay, true);
            button.removeEventListener('click', click); button.style.removeProperty('--gtec-gototop-collision-offset');
            button.classList.remove('gtec-gototop-suppressed');
            window.gtecGoToTopCollision = null;
        }
        function leave(event) { destroy(); if (event.persisted) window.addEventListener('pageshow', init, { once: true }); }
        function restore() { schedule(); visibility(); }
        resize = new ResizeObserver(schedule); resize.observe(button);
        mutation = new MutationObserver(schedule);
        const main = document.querySelector('main');
        if (main) mutation.observe(main, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-gtec-page-form-actions'] });
        for (const element of document.querySelectorAll('.open[data-kt-drawer-initialized], .open[data-kt-modal-initialized]'))
            if (enabledOverlay(element)) overlays.add(element);
        for (const name of ['show', 'shown', 'hidden']) document.addEventListener(name, onOverlay, true);
        window.addEventListener('scroll', visibility, { passive: true });
        window.addEventListener('resize', schedule); window.addEventListener('pagehide', leave, { once: true });
        window.addEventListener('pageshow', restore); button.addEventListener('click', click);
        window.gtecGoToTopCollision = { refresh: schedule, destroy };
        rebuild();
    }
    if (document.readyState === 'loading') {
        if (!window.gtecGoToTopCollisionPending) {
            window.gtecGoToTopCollisionPending = true;
            document.addEventListener('DOMContentLoaded', () => { window.gtecGoToTopCollisionPending = false; init(); }, { once: true });
        }
    } else init();
})();
