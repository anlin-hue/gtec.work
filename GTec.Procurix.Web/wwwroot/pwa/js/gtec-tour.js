(() => {
    'use strict';

    const STORAGE_KEY = 'gtec-pwa-feature-tour-v1-completed';
    let running = false;
    let index = 0;
    let nodes = null;

    const steps = [
        { selector: '#pwa-header-home', title: '返回首頁', text: '點選首頁按鈕，可隨時返回 GTec Hub 首頁。' },
        { selector: '#pwa-tour-sidebar', title: '完整功能選單', text: '點選選單按鈕，可開啟 Sidebar，在文件、現場作業、倉管與更多模組展開可用功能。' },
        { selector: '#pwa-tour-notification', title: '通知', text: '查看系統通知、待辦與需要注意的最新訊息。' },
        { selector: '#pwa-tour-avatar', title: '個人選單', text: '點選個人照片，可開啟個人檔案與設定。' },
        { selector: '#pwa-tour-settings', title: '設定常用捷徑', text: '進入「設定」後，可自行調整底部五個常用功能捷徑。', openAvatar: true },
        { selector: '#pwa-tour-bottom-nav', title: '常用功能捷徑', text: '底部五個捷徑會依你的設定顯示，方便快速進入最常使用的功能。', closeAvatar: true }
    ];

    const visible = el => !!el && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';

    function createNodes() {
        if (nodes) return nodes;
        const top = document.createElement('div');
        const left = document.createElement('div');
        const right = document.createElement('div');
        const bottom = document.createElement('div');
        [top, left, right, bottom].forEach(x => x.className = 'gtec-tour-shade');

        const focus = document.createElement('div');
        focus.className = 'gtec-tour-focus';
        const card = document.createElement('div');
        card.className = 'gtec-tour-card';
        card.innerHTML = `
            <div class="gtec-tour-title"></div>
            <div class="gtec-tour-text"></div>
            <div class="gtec-tour-footer">
                <button type="button" class="kt-btn kt-btn-sm kt-btn-ghost" data-tour-skip>略過</button>
                <div class="gtec-tour-actions">
                    <span class="gtec-tour-progress"></span>
                    <button type="button" class="kt-btn kt-btn-sm kt-btn-outline" data-tour-prev>上一步</button>
                    <button type="button" class="kt-btn kt-btn-sm kt-btn-primary" data-tour-next>下一步</button>
                </div>
            </div>`;
        document.body.append(top, left, right, bottom, focus, card);
        nodes = { top, left, right, bottom, focus, card };
        card.querySelector('[data-tour-skip]').addEventListener('click', () => finish(true));
        card.querySelector('[data-tour-prev]').addEventListener('click', () => show(index - 1));
        card.querySelector('[data-tour-next]').addEventListener('click', () => index >= steps.length - 1 ? finish(true) : show(index + 1));
        window.addEventListener('resize', () => running && show(index, false), { passive: true });
        return nodes;
    }

    function toggleAvatar(open) {
        const settings = document.querySelector('#pwa-tour-settings');
        const avatar = document.querySelector('[data-pwa-avatar-toggle="true"]');
        if (!avatar) return;
        if (open && !visible(settings)) avatar.click();
        if (!open && visible(settings)) avatar.click();
    }

    function getVisualRect(target, step) {
        if (!step.visualSelectors?.length) return target.getBoundingClientRect();

        const rects = step.visualSelectors
            .map(selector => target.querySelector(selector))
            .filter(visible)
            .map(el => el.getBoundingClientRect());

        if (!rects.length) return target.getBoundingClientRect();

        return {
            left: Math.min(...rects.map(r => r.left)),
            top: Math.min(...rects.map(r => r.top)),
            right: Math.max(...rects.map(r => r.right)),
            bottom: Math.max(...rects.map(r => r.bottom)),
            width: Math.max(...rects.map(r => r.right)) - Math.min(...rects.map(r => r.left)),
            height: Math.max(...rects.map(r => r.bottom)) - Math.min(...rects.map(r => r.top))
        };
    }

    function positionCard(rect) {
        const card = nodes.card;
        const gap = 14;
        const vw = window.innerWidth;
        const vh = window.innerHeight;
        card.style.left = '12px';
        card.style.top = '12px';
        const cw = card.offsetWidth;
        const ch = card.offsetHeight;

        let left = Math.min(Math.max(12, rect.left), vw - cw - 12);
        let top = rect.bottom + gap;
        if (top + ch > vh - 12) top = rect.top - ch - gap;
        if (top < 12) top = Math.min(vh - ch - 12, 12);
        card.style.left = `${left}px`;
        card.style.top = `${top}px`;
    }

    function renderHole(rect) {
        const pad = 0;
        const x = Math.max(0, rect.left - pad);
        const y = Math.max(0, rect.top - pad);
        const r = Math.min(window.innerWidth, rect.right + pad);
        const b = Math.min(window.innerHeight, rect.bottom + pad);
        Object.assign(nodes.top.style, { left:'0px', top:'0px', width:'100vw', height:`${y}px` });
        Object.assign(nodes.bottom.style, { left:'0px', top:`${b}px`, width:'100vw', height:`${Math.max(0, window.innerHeight-b)}px` });
        Object.assign(nodes.left.style, { left:'0px', top:`${y}px`, width:`${x}px`, height:`${Math.max(0,b-y)}px` });
        Object.assign(nodes.right.style, { left:`${r}px`, top:`${y}px`, width:`${Math.max(0,window.innerWidth-r)}px`, height:`${Math.max(0,b-y)}px` });
        Object.assign(nodes.focus.style, { left:`${x}px`, top:`${y}px`, width:`${Math.max(1,r-x)}px`, height:`${Math.max(1,b-y)}px` });
    }

    function show(nextIndex, performActions = true) {
        if (!running) return;
        index = Math.max(0, Math.min(steps.length - 1, nextIndex));
        const step = steps[index];
        if (performActions) {
            if (step.openAvatar) toggleAvatar(true);
            if (step.closeAvatar) toggleAvatar(false);
        }
        window.setTimeout(() => {
            const target = document.querySelector(step.selector);
            if (!visible(target)) {
                if (index < steps.length - 1) show(index + 1);
                else finish(true);
                return;
            }
            target.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            const rect = target.getBoundingClientRect();
            renderHole(rect);
            nodes.card.querySelector('.gtec-tour-title').textContent = step.title;
            nodes.card.querySelector('.gtec-tour-text').textContent = step.text;
            nodes.card.querySelector('.gtec-tour-progress').textContent = `${index + 1} / ${steps.length}`;
            nodes.card.querySelector('[data-tour-prev]').hidden = index === 0;
            nodes.card.querySelector('[data-tour-next]').textContent = index === steps.length - 1 ? '完成' : '下一步';
            positionCard(rect);
        }, step.openAvatar || step.closeAvatar ? 180 : 20);
    }

    function start(force = false) {
        if (running) return;
        if (!force && localStorage.getItem(STORAGE_KEY) === '1') return;
        if (!document.querySelector('#pwa-tour-logo')) return;
        createNodes();
        running = true;
        index = 0;
        Object.values(nodes).forEach(el => el.hidden = false);
        show(0);
    }

    function finish(markComplete) {
        if (!running) return;
        toggleAvatar(false);
        running = false;
        if (markComplete) localStorage.setItem(STORAGE_KEY, '1');
        if (nodes) Object.values(nodes).forEach(el => el.hidden = true);
        const url = new URL(window.location.href);
        if (url.searchParams.has('tour')) {
            url.searchParams.delete('tour');
            history.replaceState({}, '', url.pathname + url.search + url.hash);
        }
    }

    window.gtecStartFeatureTour = () => start(true);

    document.addEventListener('DOMContentLoaded', () => {
        const force = new URLSearchParams(window.location.search).get('tour') === '1';
        const isHome = /^\/pwa\/home\/?$/i.test(window.location.pathname);
        if (force || isHome) window.setTimeout(() => start(force), 700);
    });
})();
