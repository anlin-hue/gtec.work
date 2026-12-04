(function (window, document) {
    'use strict';

    const state = {
        visible: false,
        previousOverflow: ''
    };

    function elements() {
        return {
            root: document.getElementById('gtec_global_loading'),
            title: document.getElementById('gtec_global_loading_title'),
            message: document.getElementById('gtec_global_loading_message')
        };
    }

    function setText(element, value, fallback) {
        if (!element) return;
        element.textContent = value === undefined || value === null || value === '' ? fallback : String(value);
    }

    function show(options) {
        const opts = options || {};
        const el = elements();
        if (!el.root) return;

        setText(el.title, opts.title, '正在處理...');
        setText(el.message, opts.message, '請稍候。');

        if (!state.visible) {
            state.previousOverflow = document.body.style.overflow || '';
        }

        state.visible = true;
        document.body.classList.add('gtec-global-loading-open');
        document.body.setAttribute('aria-busy', 'true');
        el.root.classList.add('gtec-global-loading-show');
        el.root.setAttribute('aria-hidden', 'false');
    }

    function update(options) {
        const opts = options || {};
        const el = elements();
        if (!el.root) return;

        if (!state.visible) {
            show(opts);
            return;
        }

        if (Object.prototype.hasOwnProperty.call(opts, 'title')) {
            setText(el.title, opts.title, '正在處理...');
        }
        if (Object.prototype.hasOwnProperty.call(opts, 'message')) {
            setText(el.message, opts.message, '請稍候。');
        }
    }

    function hide() {
        const el = elements();
        if (!el.root) return;

        state.visible = false;
        el.root.classList.remove('gtec-global-loading-show');
        el.root.setAttribute('aria-hidden', 'true');
        document.body.classList.remove('gtec-global-loading-open');
        document.body.removeAttribute('aria-busy');
        document.body.style.overflow = state.previousOverflow;
    }

    window.GTecLoading = Object.freeze({
        show: show,
        update: update,
        hide: hide,
        isVisible: function () { return state.visible; }
    });
})(window, document);
