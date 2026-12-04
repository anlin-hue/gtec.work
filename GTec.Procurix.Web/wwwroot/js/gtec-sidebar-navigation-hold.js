// VERSION 660 / REVISION R14 / 2026-10-30
// Demo1 hover remains native CSS; KTToggle owns expand/collapse.
// Explicit level-2 preferences take priority over temporary navigation sessions.
(function () {
    'use strict';
    const readyEvent = 'gtec:sidebar-state-ready';
    let domReady = document.readyState !== 'loading';
    let preferencesReady = window.gtecSidebarStateReady === true;

    function initialize() {
        if (!domReady || !preferencesReady) return;
        const sidebar = document.getElementById('sidebar');
        const menu = document.getElementById('sidebar_menu');
        const control = document.getElementById('sidebar_toggle');
        if (!sidebar || !menu || !control || !window.KTToggle || sidebar.dataset.navigationHoldInitialized) return;

        // Saved preferences have finished; the earlier KTUI/layout ready handlers
        // have run. Resolve the real native component, never simulate mouseover.
        const toggle = window.KTToggle.getOrCreateInstance(control);
        if (!toggle) return;
        sidebar.dataset.navigationHoldInitialized = 'true';
        sidebar.dataset.navigationHoldRevision = 'R14';
        window.gtecSidebarNavigationHold = false;
        const desktop = window.matchMedia('(min-width: 1024px)');
        const key = 'gtec.sidebar.navigationHold';
        const temporarySession = 'TemporaryExpanded';
        const preferenceKey = 'gtec.sidebar.level2.preference';
        let preference = null;
        try {
            const saved = localStorage.getItem(preferenceKey);
            if (saved === 'Pinned' || saved === 'Collapsed') preference = saved;
        } catch (_) { /* the current page still works without storage */ }
        let held = false;
        let armed = false;
        let nativeChange = false;

        function clearPending() {
            try { sessionStorage.removeItem(key); } catch (_) { /* storage unavailable */ }
        }
        function setCollapsed(collapsed) {
            // isActive() == true means the body collapse class is present: collapsed.
            // Programmatic changes must not become explicit user preferences.
            if (toggle.isActive() === collapsed) return;
            nativeChange = true;
            try { toggle.toggle(); } finally { nativeChange = false; }
        }
        function release(restoreHover) {
            clearPending();
            held = false;
            armed = false;
            window.gtecSidebarNavigationHold = false;
            if (restoreHover) setCollapsed(true);
        }

        function isChild() {
            return menu.dataset.drilldownLevel === 'child';
        }
        function remember(value) {
            preference = value;
            try { localStorage.setItem(preferenceKey, value); } catch (_) { /* page-local preference */ }
        }
        function applyChildState(temporary) {
            if (!desktop.matches) return;
            // Explicit preferences always win, including an explicit unpin.
            if (preference) {
                release(false);
                setCollapsed(preference === 'Collapsed');
            } else if (temporary && desktop.matches) {
                held = true;
                // The pointer may already be inside after navigation; do not wait
                // for a new mouseenter before accepting a real mouseleave.
                armed = true;
                try {
                    if (sessionStorage.getItem(key) !== temporarySession) {
                        sessionStorage.setItem(key, temporarySession);
                    }
                } catch (_) { /* current-page hold still works */ }
                window.gtecSidebarNavigationHold = true;
                setCollapsed(false);
            }
        }
        function prepareNavigation(href) {
            if (!desktop.matches) return;
            const target = new URL(href, window.location.href);
            if (target.origin !== window.location.origin || !/^https?:$/.test(target.protocol)) return;
            // Child navigation retains the current session without restarting it.
            if (isChild()) return;
            clearPending();
            // Root entry still uses its destination until the child page confirms it.
            if (!isChild() && toggle.isActive() && !preference) {
                try { sessionStorage.setItem(key, target.pathname + target.search); } catch (_) { /* normal navigation */ }
            }
        }
        // Module roots are div controls, not anchors. Their shared enterModule path
        // announces the actual level-2 landing destination before location.assign.
        document.addEventListener('gtec:sidebar-module-navigation', function (event) {
            if (!event.detail || typeof event.detail.href !== 'string') return;
            prepareNavigation(event.detail.href);
        });
        toggle.on('toggle', function (event) {
            if (nativeChange || !desktop.matches) return;
            if (isChild() && held) {
                // Native 'toggle' fires BEFORE mutation. A click while temporarily
                // expanded pins the visible menu; cancel the impending collapse.
                event.cancel = true;
                remember('Pinned');
                release(false);
                setCollapsed(false);
            }
        });
        toggle.on('toggled', function () {
            if (nativeChange || !desktop.matches || !isChild()) return;
            remember(toggle.isActive() ? 'Collapsed' : 'Pinned');
            release(false);
        });
        // Drilldown also supports in-page entry (document modules and same URL).
        // Observe its existing marker; no Razor or menu structure changes needed.
        let child = isChild();
        new MutationObserver(function () {
            const nextChild = isChild();
            if (nextChild === child) return;
            const wasCollapsed = toggle.isActive();
            child = nextChild;
            if (child) applyChildState(wasCollapsed);
            else release(held);
        }).observe(menu, { attributes: true, attributeFilter: ['data-drilldown-level'] });
        sidebar.addEventListener('mouseenter', function () {
            if (held && desktop.matches) armed = true;
        });
        sidebar.addEventListener('mouseleave', function () {
            if (held && armed && desktop.matches) release(true);
        });
        desktop.addEventListener('change', function () {
            if (!desktop.matches && held) release(true);
        });

        // Read-only support snapshot; no console logging or UI changes.
        window.gtecSidebarNavigationHoldState = function () {
            let storedTarget = null;
            try { storedTarget = sessionStorage.getItem(key); } catch (_) { /* read only */ }
            return { revision: 'R14', preferencesReady: preferencesReady,
                initialized: true, desktop: desktop.matches, held: held, armed: armed,
                preference: preference, state: held ? 'TemporaryExpanded' : (toggle.isActive() ? 'Collapsed' : 'Pinned'),
                pending: storedTarget,
                current: window.location.pathname + window.location.search,
                collapsed: toggle.isActive() };
        };

        let pending = null;
        try { pending = sessionStorage.getItem(key); } catch (_) { /* storage unavailable */ }
        if (desktop.matches && isChild()) {
            // Keep an active temporary session across child navigation and GET reload.
            // Explicit preferences are checked first inside applyChildState.
            applyChildState(pending === temporarySession ||
                pending === window.location.pathname + window.location.search);
        } else {
            release(false);
        }

    }

    function onPreferencesReady() {
        preferencesReady = true;
        initialize();
    }
    function onDomReady() {
        domReady = true;
        preferencesReady = window.gtecSidebarStateReady === true;
        initialize();
    }
    document.addEventListener(readyEvent, onPreferencesReady, { once: true });
    if (domReady) initialize();
    else document.addEventListener('DOMContentLoaded', onDomReady, { once: true });
})();
