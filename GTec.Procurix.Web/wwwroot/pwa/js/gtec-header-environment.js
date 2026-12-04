(function () {
    'use strict';

    function byId(id) { return document.getElementById(id); }
    function setText(id, value) { var el = byId(id); if (el) el.textContent = value; }
    function setSwitch(id, checked, disabled) {
        var el = byId(id);
        if (!el) return;
        el.checked = !!checked;
        el.disabled = !!disabled;
    }

    async function queryPermission(name) {
        if (!navigator.permissions?.query) return null;
        try {
            return await navigator.permissions.query({ name: name });
        } catch {
            return null;
        }
    }

    async function refreshGps() {
        var toggle = byId('pwa-header-gps-switch');
        if (!toggle) return;
        if (!window.isSecureContext || !navigator.geolocation) {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-gps-status', '不支援');
            return;
        }

        var permission = await queryPermission('geolocation');
        if (permission?.state === 'granted') {
            setSwitch(toggle.id, true, true);
            setText('pwa-header-gps-status', '已允許');
        } else if (permission?.state === 'denied') {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-gps-status', '已封鎖');
        } else {
            setSwitch(toggle.id, false, false);
            setText('pwa-header-gps-status', '待授權');
        }
    }

    function requestGps() {
        var toggle = byId('pwa-header-gps-switch');
        if (!toggle || !toggle.checked) return;
        toggle.disabled = true;
        setText('pwa-header-gps-status', '要求權限');
        navigator.geolocation.getCurrentPosition(
            function () {
                setSwitch(toggle.id, true, true);
                setText('pwa-header-gps-status', '已允許');
            },
            async function () {
                await refreshGps();
            },
            { enableHighAccuracy: false, timeout: 15000, maximumAge: 60000 }
        );
    }

    async function refreshCamera() {
        var toggle = byId('pwa-header-camera-switch');
        if (!toggle) return;
        if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-camera-status', '不支援');
            return;
        }

        var permission = await queryPermission('camera');
        if (permission?.state === 'granted') {
            setSwitch(toggle.id, true, true);
            setText('pwa-header-camera-status', '已允許');
        } else if (permission?.state === 'denied') {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-camera-status', '已封鎖');
        } else {
            setSwitch(toggle.id, false, false);
            setText('pwa-header-camera-status', '待授權');
        }
    }

    async function requestCamera() {
        var toggle = byId('pwa-header-camera-switch');
        if (!toggle || !toggle.checked) return;
        toggle.disabled = true;
        setText('pwa-header-camera-status', '要求權限');
        try {
            var stream = await navigator.mediaDevices.getUserMedia({ video: true, audio: false });
            stream.getTracks().forEach(function (track) { track.stop(); });
            setSwitch(toggle.id, true, true);
            setText('pwa-header-camera-status', '已允許');
        } catch {
            await refreshCamera();
        }
    }

    function refreshNotification() {
        var toggle = byId('pwa-header-notification-switch');
        if (!toggle) return;
        if (!window.isSecureContext || !('Notification' in window)) {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-notification-status', '不支援');
            return;
        }

        if (Notification.permission === 'granted') {
            setSwitch(toggle.id, true, true);
            setText('pwa-header-notification-status', '已允許');
        } else if (Notification.permission === 'denied') {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-notification-status', '已封鎖');
        } else {
            setSwitch(toggle.id, false, false);
            setText('pwa-header-notification-status', '待授權');
        }
    }

    async function requestNotification() {
        var toggle = byId('pwa-header-notification-switch');
        if (!toggle || !toggle.checked) return;
        toggle.disabled = true;
        setText('pwa-header-notification-status', '要求權限');
        try {
            await Notification.requestPermission();
        } finally {
            refreshNotification();
        }
    }

    async function refreshPush() {
        var toggle = byId('pwa-header-push-switch');
        if (!toggle) return;
        if (!window.isSecureContext || !('serviceWorker' in navigator) || !('PushManager' in window)) {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-push-status', '不支援');
            return;
        }

        try {
            var registration = await navigator.serviceWorker.ready;
            var subscription = await registration.pushManager.getSubscription();
            if (subscription) {
                setSwitch(toggle.id, true, true);
                setText('pwa-header-push-status', '已訂閱');
                return;
            }
        } catch { }

        if ('Notification' in window && Notification.permission === 'granted') {
            setSwitch(toggle.id, true, true);
            setText('pwa-header-push-status', '環境已啟用');
        } else if ('Notification' in window && Notification.permission === 'denied') {
            setSwitch(toggle.id, false, true);
            setText('pwa-header-push-status', '已封鎖');
        } else {
            setSwitch(toggle.id, false, false);
            setText('pwa-header-push-status', '待授權');
        }
    }

    async function enablePushPrerequisites() {
        var toggle = byId('pwa-header-push-switch');
        if (!toggle || !toggle.checked) return;
        toggle.disabled = true;
        setText('pwa-header-push-status', '啟用環境');
        try {
            if ('Notification' in window && Notification.permission === 'default') {
                await Notification.requestPermission();
            }
            if (Notification.permission !== 'granted') {
                setSwitch(toggle.id, false, Notification.permission === 'denied');
                setText('pwa-header-push-status', Notification.permission === 'denied' ? '已封鎖' : '待授權');
                return;
            }
            await navigator.serviceWorker.ready;
            // 594 只確認 Push 執行環境與通知權限。實際 PushSubscription / VAPID 在後續通知模組處理。
            setSwitch(toggle.id, true, true);
            setText('pwa-header-push-status', '環境已啟用');
        } catch {
            setSwitch(toggle.id, false, false);
            setText('pwa-header-push-status', '啟用失敗');
        }
    }


    async function initialize() {
        var gps = byId('pwa-header-gps-switch');
        var camera = byId('pwa-header-camera-switch');
        var push = byId('pwa-header-push-switch');
        var notification = byId('pwa-header-notification-switch');
        if (!gps && !camera && !push && !notification) return;

        await Promise.all([refreshGps(), refreshCamera(), refreshPush()]);
        refreshNotification();

        gps?.addEventListener('change', function () {
            if (gps.checked) requestGps();
            else refreshGps();
        });

        camera?.addEventListener('change', function () {
            if (camera.checked) requestCamera();
            else refreshCamera();
        });

        notification?.addEventListener('change', function () {
            if (notification.checked) requestNotification();
            else refreshNotification();
        });

        push?.addEventListener('change', function () {
            if (push.checked) enablePushPrerequisites();
            else refreshPush();
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initialize, { once: true });
    } else {
        initialize();
    }
}());
