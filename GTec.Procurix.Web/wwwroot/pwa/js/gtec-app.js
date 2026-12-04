(() => {
    'use strict';

    let deferredInstallPrompt = window.gtecPwaInstallPrompt || null;

    const byId = id => document.getElementById(id);
    const text = value => value === null || value === undefined || value === '' ? '不支援／無法取得' : String(value);
    const yesNo = value => value ? '是' : '否';
    const isStandalone = () =>
        window.matchMedia('(display-mode: standalone)').matches ||
        window.matchMedia('(display-mode: window-controls-overlay)').matches ||
        window.matchMedia('(display-mode: fullscreen)').matches ||
        window.matchMedia('(display-mode: minimal-ui)').matches ||
        window.navigator.standalone === true ||
        window.navigator.windowControlsOverlay?.visible === true;
    const isIos = () => /iphone|ipad|ipod/i.test(navigator.userAgent);
    const isAndroid = () => /android/i.test(navigator.userAgent);

    function setHidden(element, hidden) {
        if (element) element.hidden = hidden;
    }

    function setInstallMessage(message) {
        const element = byId('install-app-message');
        if (element) element.textContent = message;
    }

    function updateInstallUi() {
        const card = byId('pwa-install-card');
        const button = byId('install-app-button');
        const badge = byId('pwa-mode-badge');
        const description = byId('install-app-description');

        if (!card) return;

        if (isStandalone()) {
            setHidden(card, true);
            setHidden(button, true);
            return;
        }

        // 未以獨立 App 模式執行時，一律保留安裝入口；避免瀏覽器尚未送出
        // beforeinstallprompt 時整個安裝區塊消失。
        setHidden(card, false);
        setHidden(button, false);

        if (isIos()) {
            if (badge) badge.textContent = '加入主畫面';
            if (description) description.textContent = '請使用 Safari 將 GTec Hub 加入主畫面。';
            if (button) {
                button.dataset.installMode = 'instructions';
                button.innerHTML = '<span class="ki-filled ki-share"></span>顯示安裝方式';
            }
            setInstallMessage('點選 Safari 的分享按鈕，再選擇「加入主畫面」。');
            return;
        }

        if (deferredInstallPrompt) {
            if (badge) badge.textContent = '可安裝';
            if (description) description.textContent = '將 GTec Hub 安裝至手機或電腦。';
            if (button) {
                button.dataset.installMode = 'prompt';
                button.innerHTML = '<span class="ki-filled ki-down"></span>安裝 GTec Hub';
            }
            setInstallMessage('按下安裝後，依瀏覽器提示完成安裝。');
            return;
        }

        if (badge) badge.textContent = '安裝說明';
        if (description) description.textContent = '可將 GTec Hub 安裝至主畫面或桌面。';
        if (button) {
            button.dataset.installMode = 'instructions';
            button.innerHTML = '<span class="ki-filled ki-down"></span>安裝 GTec Hub';
        }
        setInstallMessage(isAndroid()
            ? '若按下後未出現系統安裝視窗，請開啟 Chrome 右上角選單，選擇「安裝應用程式」或「加到主畫面」。'
            : '若瀏覽器未顯示安裝視窗，請從瀏覽器選單選擇「安裝 GTec Hub」或「建立捷徑」。');
    }

    async function handleInstallClick() {
        if (isStandalone()) {
            updateInstallUi();
            return;
        }

        if (deferredInstallPrompt) {
            deferredInstallPrompt.prompt();
            const choice = await deferredInstallPrompt.userChoice;
            deferredInstallPrompt = null;
            window.gtecPwaInstallPrompt = null;

            if (choice?.outcome === 'accepted') {
                setInstallMessage('安裝完成後將開啟 GTec Hub 環境測試。');
                window.location.assign('/Pwa');
                return;
            } else {
                setInstallMessage('已取消安裝，之後仍可從此處重新安裝。');
            }
            updateInstallUi();
            return;
        }

        if (isIos()) {
            setInstallMessage('Safari：點選分享按鈕，再選擇「加入主畫面」。');
        } else if (isAndroid()) {
            setInstallMessage('Chrome：點選右上角三點選單，再選擇「安裝應用程式」或「加到主畫面」。');
        } else {
            setInstallMessage('請開啟瀏覽器選單，選擇「安裝 GTec Hub」或網址列右側的安裝圖示。');
        }
    }

    function syncChromiumInstallState() {
        if (window.gtecPwaInstallPrompt && !deferredInstallPrompt) {
            deferredInstallPrompt = window.gtecPwaInstallPrompt;
        }

        const status = byId('pwa-install-chromium-status');
        const button = byId('pwa-install-chromium');
        if (!status || !button) return;

        if (isStandalone()) {
            status.textContent = '已安裝並以獨立視窗執行';
            return;
        }

        if (deferredInstallPrompt) {
            status.textContent = '可安裝，點選後開啟瀏覽器原生安裝視窗';
            return;
        }

        if (!window.isSecureContext) {
            status.textContent = '目前不是 HTTPS 安全環境，無法安裝';
            return;
        }

        if (!('serviceWorker' in navigator)) {
            status.textContent = '此瀏覽器不支援 Service Worker';
            return;
        }

        status.textContent = window.gtecPwaInstallPromptSeen
            ? '安裝提示已被使用／取消，請重新載入後再試'
            : '瀏覽器目前尚未提供原生安裝提示';
    }

    async function promptChromiumInstall() {
        if (window.gtecPwaInstallPrompt) deferredInstallPrompt = window.gtecPwaInstallPrompt;
        syncChromiumInstallState();

        if (isStandalone()) {
            window.gtecShowToast?.({
                type: 'info',
                title: 'GTec Hub 已安裝',
                message: '目前已經以獨立應用程式模式執行。'
            });
            return;
        }

        if (!deferredInstallPrompt) {
            try {
                if ('serviceWorker' in navigator && window.isSecureContext) {
                    const registration = await navigator.serviceWorker.ready;
                    await registration.update();
                }
            } catch { }

            // Give Chromium a short opportunity to re-evaluate installability after SW update.
            await new Promise(resolve => setTimeout(resolve, 500));
            if (window.gtecPwaInstallPrompt) deferredInstallPrompt = window.gtecPwaInstallPrompt;

            if (!deferredInstallPrompt) {
                syncChromiumInstallState();
                const details = [
                    `HTTPS: ${window.isSecureContext ? 'OK' : 'NG'}`,
                    `Service Worker: ${'serviceWorker' in navigator ? '支援' : '不支援'}`,
                    `SW 控制頁面: ${navigator.serviceWorker?.controller ? '是' : '否'}`,
                    `beforeinstallprompt: ${window.gtecPwaInstallPromptSeen ? '曾收到但目前不可重用' : '尚未收到'}`
                ].join('；');

                window.gtecShowToast?.({
                    type: 'warning',
                    title: '瀏覽器目前未提供原生安裝提示',
                    message: details + '。若網址列仍顯示「在應用程式中開啟」，代表瀏覽器仍判定 GTec Hub 已安裝；請從 Chrome / Edge 的「應用程式管理」完整移除，而不是只刪除桌面捷徑，完成後重新整理此頁再安裝。',
                    timeout: 10000
                });
                return;
            }
        }

        try {
            deferredInstallPrompt.prompt();
            const choice = await deferredInstallPrompt.userChoice;
            deferredInstallPrompt = null;

            if (choice?.outcome === 'accepted') {
                window.gtecShowToast?.({
                    type: 'success',
                    title: 'GTec Hub 安裝中',
                    message: '請依瀏覽器原生安裝視窗完成安裝。'
                });
            }
        } catch (error) {
            console.warn('GTec Hub install prompt failed.', error);
            window.gtecShowToast?.({
                type: 'warning',
                title: '無法叫出安裝視窗',
                message: '請重新整理頁面後再試，或從 Chrome / Edge 的「應用程式」選單安裝 GTec Hub。',
                timeout: 7000
            });
        } finally {
            updateInstallUi();
        }
    }


    window.gtecTestNativeInstall = async function () {
        const promptEvent = window.gtecPwaInstallPrompt || deferredInstallPrompt;

        if (isStandalone()) {
            window.gtecShowToast?.({
                type: 'info',
                title: 'GTec Hub 已安裝',
                message: '目前已經以獨立應用程式模式執行。'
            });
            return;
        }

        if (!promptEvent) {
            window.gtecShowToast?.({
                type: 'warning',
                title: '目前無法直接安裝',
                message: '瀏覽器目前沒有提供原生 PWA 安裝事件，請重新整理頁面後再試。',
                timeout: 7000
            });
            console.warn('[GTec Hub] Native install: beforeinstallprompt is not available.');
            return;
        }

        try {
            await promptEvent.prompt();
            const choice = await promptEvent.userChoice;

            deferredInstallPrompt = null;
            window.gtecPwaInstallPrompt = null;
            syncChromiumInstallState();

            if (choice?.outcome === 'accepted') {
                window.gtecShowToast?.({
                    type: 'success',
                    title: 'GTec Hub 安裝中',
                    message: '請依瀏覽器原生安裝視窗完成安裝。'
                });
            }
        } catch (error) {
            console.error('[GTec Hub] Native install failed.', error);
            window.gtecShowToast?.({
                type: 'warning',
                title: '無法叫出安裝視窗',
                message: error?.message || '瀏覽器未能開啟原生 PWA 安裝視窗。',
                timeout: 7000
            });
        }
    };

    async function getDeviceInfo() {
        const nav = navigator;
        const connection = nav.connection || nav.mozConnection || nav.webkitConnection;
        let storage = null;
        let battery = null;

        try {
            if (nav.storage?.estimate) storage = await nav.storage.estimate();
        } catch { }

        try {
            if (nav.getBattery) battery = await nav.getBattery();
        } catch { }

        const items = [
            ['PWA 執行模式', isStandalone() ? '已安裝／獨立視窗' : '瀏覽器頁籤'],
            ['HTTPS 安全環境', window.isSecureContext ? '是' : '否'],
            ['Service Worker', 'serviceWorker' in navigator ? '支援' : '不支援'],
            ['GPS API', navigator.geolocation ? '支援' : '不支援'],
            ['相機 API', navigator.mediaDevices?.getUserMedia ? '支援' : '不支援'],
            ['通知 API', 'Notification' in window ? ('支援／' + Notification.permission) : '不支援'],
            ['原生安裝提示', deferredInstallPrompt ? '瀏覽器已提供' : '瀏覽器尚未提供'],
            ['裝置類型', /Mobi|Android|iPhone|iPad/i.test(nav.userAgent) ? '行動裝置' : '桌面／其他裝置'],
            ['作業平台', nav.userAgentData?.platform || nav.platform],
            ['瀏覽器語言', nav.language],
            ['螢幕尺寸', `${screen.width} × ${screen.height} CSS px`],
            ['可用螢幕', `${screen.availWidth} × ${screen.availHeight} CSS px`],
            ['目前視窗', `${window.innerWidth} × ${window.innerHeight} CSS px`],
            ['像素比例', window.devicePixelRatio],
            ['最大觸控點數', nav.maxTouchPoints],
            ['觸控支援', yesNo(('ontouchstart' in window) || nav.maxTouchPoints > 0)],
            ['網路狀態', nav.onLine ? '線上' : '離線'],
            ['連線類型', connection?.effectiveType],
            ['估計下行速度', connection?.downlink ? `${connection.downlink} Mbps` : null],
            ['省流量模式', connection ? yesNo(connection.saveData) : null],
            ['邏輯處理器', nav.hardwareConcurrency],
            ['裝置記憶體', nav.deviceMemory ? `${nav.deviceMemory} GB（約略值）` : null],
            ['儲存空間配額', storage?.quota ? formatBytes(storage.quota) : null],
            ['目前儲存用量', storage?.usage !== undefined ? formatBytes(storage.usage) : null],
            ['電池電量', battery ? `${Math.round(battery.level * 100)}%` : null],
            ['充電狀態', battery ? (battery.charging ? '充電中' : '未充電') : null],
            ['時區', Intl.DateTimeFormat().resolvedOptions().timeZone],
            ['User Agent', nav.userAgent]
        ];

        renderDeviceInfo(items);
        updateInstallUi();
    }

    function formatBytes(bytes) {
        if (!Number.isFinite(bytes)) return null;
        const units = ['B', 'KB', 'MB', 'GB', 'TB'];
        let value = bytes;
        let index = 0;
        while (value >= 1024 && index < units.length - 1) {
            value /= 1024;
            index++;
        }
        return `${value.toFixed(index === 0 ? 0 : 1)} ${units[index]}`;
    }

    function renderDeviceInfo(items) {
        const list = byId('device-info-list');
        if (!list) return;
        list.replaceChildren(...items.map(([label, value]) => {
            const row = document.createElement('div');
            row.className = 'border-b border-border p-4 sm:odd:border-e';
            const dt = document.createElement('dt');
            dt.className = 'text-xs text-secondary-foreground';
            const dd = document.createElement('dd');
            dd.className = 'mt-1 break-words text-sm text-mono';
            dt.textContent = label;
            dd.textContent = text(value);
            row.append(dt, dd);
            return row;
        }));
    }

    async function registerServiceWorker() {
        if (!('serviceWorker' in navigator) || !window.isSecureContext) return;

        try {
            const registration = await navigator.serviceWorker.register('/service-worker.js?v=057', { scope: '/' });
            await registration.update();
        } catch (error) {
            console.error('GTec Hub Service Worker 註冊失敗。', error);
        }
    }

    function redirectStandaloneLanding() {
        const normalizedPath = (window.location.pathname || '').replace(/\/+$/, '').toLowerCase();
        if (normalizedPath !== '/pwa' || !isStandalone()) {
            return false;
        }

        window.location.replace('/Pwa/Home');
        return true;
    }

    function initializeDeviceInfoSwitch() {
        const toggle = byId('device-info-switch');
        const detail = byId('device-info-detail');
        const badge = byId('device-info-status-badge');
        if (!toggle || !detail) return;

        toggle.addEventListener('change', async () => {
            setHidden(detail, !toggle.checked);
            if (toggle.checked) {
                if (badge) {
                    badge.textContent = '讀取中';
                    badge.className = 'kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline kt-badge-warning';
                }
                await getDeviceInfo();
                if (badge) {
                    badge.textContent = '已顯示';
                    badge.className = 'kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline kt-badge-success';
                }
            } else if (badge) {
                badge.textContent = '可讀取';
                badge.className = 'kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline';
            }
        });
    }

    function detectSharePlatform() {
        const ua = navigator.userAgent || '';
        const platform = navigator.userAgentData?.platform || navigator.platform || '';
        const touchPoints = Number(navigator.maxTouchPoints || 0);
        const isIOS = /iPhone|iPad|iPod/i.test(ua) || (/Mac/i.test(platform) && touchPoints > 1);
        if (isIOS) return 'ios';
        if (/Android/i.test(ua)) return 'android';
        return 'default';
    }

    function applyPlatformShareIcons(root = document) {
        document.documentElement.dataset.gtecSharePlatform = detectSharePlatform();
        const selectors = [
            '[data-pwa-announcement-share]',
            '[data-pwa-vendor-share]',
            '[data-pwa-shortlink-share]',
            '[data-pwa-attachment-action="share"]',
            '[data-pwa-attachment-action="share-link"]'
        ].join(',');

        const targets = [];
        if (root instanceof Element && root.matches(selectors)) targets.push(root);
        root.querySelectorAll?.(selectors).forEach(el => targets.push(el));

        targets.forEach(target => {
            if (target.querySelector('.gtec-platform-share-icon')) return;
            const icon = target.querySelector('i.ki-paper-plane');
            if (!icon) return;
            const wrapper = document.createElement('span');
            wrapper.className = 'gtec-platform-share-icon';
            icon.replaceWith(wrapper);
            wrapper.appendChild(icon);
        });
    }

    function initializePlatformShareIcons() {
        applyPlatformShareIcons(document);
        if (!document.body || typeof MutationObserver !== 'function') return;
        const observer = new MutationObserver(mutations => {
            for (const mutation of mutations) {
                mutation.addedNodes.forEach(node => {
                    if (node instanceof Element) applyPlatformShareIcons(node);
                });
            }
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    function initializeApp() {
        if (redirectStandaloneLanding()) return;

        byId('install-app-button')?.addEventListener('click', handleInstallClick);
        byId('pwa-install-chromium')?.addEventListener('click', promptChromiumInstall);
        byId('refresh-device-info')?.addEventListener('click', getDeviceInfo);

        window.addEventListener('online', () => { if (byId('device-info-switch')?.checked) getDeviceInfo(); });
        window.addEventListener('offline', () => { if (byId('device-info-switch')?.checked) getDeviceInfo(); });

        if (window.gtecPwaInstallPrompt) deferredInstallPrompt = window.gtecPwaInstallPrompt;
        updateInstallUi();
        syncChromiumInstallState();
        initializeDeviceInfoSwitch();
        initializePlatformShareIcons();
        registerServiceWorker().finally(syncChromiumInstallState);
    }

    window.addEventListener('gtec:pwa-install-ready', () => {
        deferredInstallPrompt = window.gtecPwaInstallPrompt;
        updateInstallUi();
        syncChromiumInstallState();
    });

    window.addEventListener('beforeinstallprompt', event => {
        // Fallback listener. The primary capture runs inline in <head> before deferred scripts.
        event.preventDefault();
        deferredInstallPrompt = event;
        window.gtecPwaInstallPrompt = event;
        window.gtecPwaInstallPromptSeen = true;
        updateInstallUi();
        syncChromiumInstallState();
    });

    window.addEventListener('appinstalled', () => {
        deferredInstallPrompt = null;
        window.gtecPwaInstallPrompt = null;
        window.location.replace('/Pwa');
    });

    window.matchMedia('(display-mode: standalone)').addEventListener?.('change', updateInstallUi);

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initializeApp, { once: true });
    } else {
        initializeApp();
    }
})();
