(function () {
    'use strict';

    function getSidebarParts() {
        var sidebar = document.getElementById('sidebar');
        var menu = document.getElementById('sidebar_menu');
        var scrollable = document.getElementById('sidebar_scrollable');
        if (!sidebar || !menu || !scrollable) {
            return null;
        }

        return { sidebar: sidebar, menu: menu, scrollable: scrollable };
    }

    function getActiveItem(menu) {
        return menu.querySelector('.kt-menu-item.active') ||
               menu.querySelector('.kt-menu-link.active') ||
               menu.querySelector('.kt-menu-item.here.show .kt-menu-item.active');
    }

    function scrollActiveItemIntoView() {
        var parts = getSidebarParts();
        if (!parts) {
            return;
        }

        var activeItem = getActiveItem(parts.menu);
        if (!activeItem) {
            return;
        }

        var scrollRect = parts.scrollable.getBoundingClientRect();
        var itemRect = activeItem.getBoundingClientRect();
        var itemTop = itemRect.top - scrollRect.top + parts.scrollable.scrollTop;
        var targetTop = itemTop - ((parts.scrollable.clientHeight - itemRect.height) / 2);
        var maxTop = Math.max(0, parts.scrollable.scrollHeight - parts.scrollable.clientHeight);

        parts.scrollable.scrollTop = Math.max(0, Math.min(targetTop, maxTop));
    }

    function scheduleScroll() {
        // KTUI calculates scrollable height after DOM ready; run once after initialization
        // and once more on the next frame so the active item is positioned correctly.
        window.requestAnimationFrame(function () {
            scrollActiveItemIntoView();
            window.setTimeout(scrollActiveItemIntoView, 80);
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', scheduleScroll, { once: true });
    } else {
        scheduleScroll();
    }

    // On mobile the site sidebar is rendered as a KTUI Drawer. Re-center the active
    // item every time the drawer is opened, without animation.
    document.addEventListener('click', function (event) {
        var toggle = event.target.closest('[data-kt-drawer-toggle="#sidebar"]');
        if (!toggle) {
            return;
        }

        window.setTimeout(scrollActiveItemIntoView, 120);
    });

    window.GTecSidebarActiveScroll = {
        scrollToActive: scrollActiveItemIntoView
    };
})();
