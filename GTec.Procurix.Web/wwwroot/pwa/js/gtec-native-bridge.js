(function () {
    'use strict';

    const pending = new Map();
    const preferenceKey = 'gtec.native.preferred';

    function createId() {
        return 'nb-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10);
    }

    function isAvailable() {
        if (window.__gtecNativeAvailable === true) return true;
        // MAUI WebView 會加上專用 User-Agent，作為 JS flag 之外的穩定第二辨識來源。
        return /GTecHubMobile\//i.test(window.navigator.userAgent || '');
    }

    function isPreferred() {
        const value = window.localStorage.getItem(preferenceKey);
        return value === null ? true : value === 'true';
    }

    function setPreferred(value) {
        window.localStorage.setItem(preferenceKey, value ? 'true' : 'false');
        window.dispatchEvent(new CustomEvent('gtec:native-preference-changed', { detail: { preferred: !!value } }));
    }

    function call(action, payload, timeoutMs) {
        return new Promise((resolve, reject) => {
            if (!isAvailable()) {
                reject(new Error('目前不是 GTec Mobile App，無法呼叫 MAUI 原生功能。'));
                return;
            }

            const id = createId();
            const timeout = window.setTimeout(() => {
                pending.delete(id);
                reject(new Error('原生功能回應逾時。'));
            }, Number.isFinite(timeoutMs) ? timeoutMs : 60000);

            pending.set(id, { resolve, reject, timeout });
            const encodedPayload = encodeURIComponent(JSON.stringify(payload || {}));
            const url = 'gtec-native://invoke?id=' + encodeURIComponent(id)
                + '&action=' + encodeURIComponent(action)
                + '&payload=' + encodedPayload;
            window.location.href = url;
        });
    }

    function complete(id, success, result) {
        const request = pending.get(id);
        if (!request) return;
        pending.delete(id);
        window.clearTimeout(request.timeout);

        if (success) {
            request.resolve(result);
            return;
        }

        const message = result && result.message ? result.message : '原生功能執行失敗。';
        request.reject(new Error(message));
    }

    window.gtecNative = {
        isAvailable,
        isPreferred,
        setPreferred,
        call,
        ping: () => call('ping'),
        getDeviceInfo: () => call('deviceInfo'),
        getPermissionStatus: () => call('permissionStatus'),
        requestLocationPermission: () => call('requestLocationPermission'),
        requestCameraPermission: () => call('requestCameraPermission'),
        getNotificationPermissionStatus: () => call('notificationPermissionStatus'),
        requestNotificationPermission: () => call('requestNotificationPermission'),
        getLocation: () => call('getLocation'),
        dialPhone: phone => call('dialPhone', { phone }),
        composeSms: (phone, message) => call('composeSms', { phone, message }),
        openFile: () => call('openFile', {}, 120000),
        takePhoto: () => call('takePhoto', {}, 120000),
        shareText: (text, title, url) => call('shareText', { text, title, url }),
        shareRemoteFile: options => call('shareRemoteFile', options || {}, 120000),
        saveRemoteFile: options => call('saveRemoteFile', options || {}, 120000),
        openRemoteFile: options => call('openRemoteFile', options || {}, 120000),
        haptic: () => call('haptic'),
        __complete: complete
    };

    window.dispatchEvent(new CustomEvent('gtec:native-bridge-loaded', {
        detail: { available: isAvailable(), preferred: isPreferred() }
    }));
}());
