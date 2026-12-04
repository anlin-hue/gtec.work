(function () {
    'use strict';

    var stream = null;
    function byId(id) { return document.getElementById(id); }
    function setHidden(element, hidden) { if (element) element.hidden = hidden; }

    function setBadge(text, tone) {
        var badge = byId('camera-status-badge');
        if (!badge) return;
        badge.textContent = text;
        badge.className = 'kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline';
        if (tone === 'success') badge.classList.add('kt-badge-success');
        else if (tone === 'warning') badge.classList.add('kt-badge-warning');
        else if (tone === 'danger') badge.classList.add('kt-badge-destructive');
    }

    function setState(state, message, tone) {
        setBadge(state, tone);
        var help = byId('camera-message');
        if (help) help.textContent = message;
    }

    function stopCamera(updateUi) {
        if (stream) {
            stream.getTracks().forEach(function (track) { track.stop(); });
            stream = null;
        }
        var video = byId('camera-preview');
        if (video) video.srcObject = null;
        setHidden(byId('capture-camera'), true);
        setHidden(byId('stop-camera'), true);
        if (updateUi !== false) {
            var toggle = byId('camera-permission-switch');
            if (toggle) toggle.checked = false;
            setState('已關閉', '相機串流已關閉；再次開啟 Switch 可重新測試。');
        }
    }

    function nativeBridgeAvailable() {
        return window.gtecNative?.isAvailable?.() && window.gtecNative?.isPreferred?.();
    }

    async function refreshNativeCameraPermission() {
        var toggle = byId('camera-permission-switch');
        if (!toggle || !nativeBridgeAvailable()) return false;
        try {
            var permissions = await window.gtecNative.getPermissionStatus();
            var granted = String(permissions?.camera || '').toLowerCase() === 'granted';
            toggle.disabled = false;
            toggle.checked = granted;
            setState(granted ? 'MAUI 已允許' : 'MAUI 待授權',
                granted ? 'GTec Hub Mobile 已取得 Android 相機權限。' : '開啟 Switch 後，由 GTec Hub Mobile 要求 Android 相機權限。',
                granted ? 'success' : undefined);
            return true;
        } catch (error) {
            toggle.disabled = false;
            setState('MAUI 權限檢查失敗', error?.message || '無法讀取原生相機權限。', 'danger');
            return true;
        }
    }

    async function requestNativeCameraPermission() {
        var toggle = byId('camera-permission-switch');
        if (!toggle) return;
        toggle.disabled = true;
        setState('MAUI 要求權限', '正在要求 Android 相機權限。', 'warning');
        try {
            var result = await window.gtecNative.requestCameraPermission();
            toggle.checked = result?.granted === true;
            setState(result?.granted === true ? 'MAUI 已允許' : 'MAUI 未允許',
                result?.granted === true ? 'Android 相機權限已允許。' : 'Android 相機權限未允許，請至 App 權限設定調整。',
                result?.granted === true ? 'success' : 'danger');
        } catch (error) {
            toggle.checked = false;
            setState('MAUI 授權失敗', error?.message || '無法要求原生相機權限。', 'danger');
        } finally {
            toggle.disabled = false;
        }
    }

    async function enableCamera() {
        var toggle = byId('camera-permission-switch');
        if (nativeBridgeAvailable()) {
            await requestNativeCameraPermission();
            return;
        }
        if (!window.isSecureContext) {
            if (toggle) { toggle.checked = false; toggle.disabled = true; }
            setState('不可使用', '目前不是 HTTPS 安全連線，瀏覽器禁止使用相機。', 'danger');
            return;
        }
        if (!navigator.mediaDevices?.getUserMedia) {
            if (toggle) { toggle.checked = false; toggle.disabled = true; }
            setState('不支援', '此瀏覽器不支援相機存取功能。', 'danger');
            return;
        }

        if (toggle) toggle.disabled = true;
        setState('要求權限', '正在要求相機權限，請在系統提示中選擇允許。', 'warning');
        try {
            stopCamera(false);
            stream = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: { ideal: 'environment' } },
                audio: false
            });
            var video = byId('camera-preview');
            if (video) {
                video.srcObject = stream;
                await video.play();
            }
            setHidden(byId('camera-detail'), false);
            setHidden(byId('camera-preview-wrapper'), false);
            setHidden(byId('camera-photo'), true);
            setHidden(byId('capture-camera'), false);
            setHidden(byId('stop-camera'), false);
            if (toggle) toggle.checked = true;
            setState('已允許', '相機權限已允許，測試預覽已開啟。', 'success');
        } catch (error) {
            if (toggle) toggle.checked = false;
            var message = error?.name === 'NotAllowedError'
                ? '相機權限已被拒絕或封鎖，請到瀏覽器網站設定將「相機」改為允許。'
                : '無法開啟相機：' + (error?.message || '未知錯誤');
            setState('未允許', message, 'danger');
        } finally {
            if (toggle) toggle.disabled = false;
        }
    }

    function capturePhoto() {
        var video = byId('camera-preview');
        var canvas = byId('camera-canvas');
        var photo = byId('camera-photo');
        if (!video || !canvas || !photo || !video.videoWidth) return;
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
        photo.src = canvas.toDataURL('image/jpeg', .9);
        setHidden(photo, false);
        setState('測試完成', '測試照片只存在目前頁面，不會上傳或儲存。', 'success');
    }

    function initialize() {
        var toggle = byId('camera-permission-switch');
        if (!toggle) return;
        toggle.addEventListener('change', function () {
            if (toggle.checked) enableCamera();
            else if (nativeBridgeAvailable()) {
                toggle.checked = true;
                setState('MAUI 已允許', 'Android 權限需由系統 App 權限設定撤銷。', 'success');
            } else stopCamera(true);
        });
        byId('capture-camera')?.addEventListener('click', capturePhoto);
        byId('stop-camera')?.addEventListener('click', function () { stopCamera(true); });
        window.addEventListener('pagehide', function () { stopCamera(false); });
        window.addEventListener('gtec:native-ready', refreshNativeCameraPermission);
        window.addEventListener('gtec:native-preference-changed', refreshNativeCameraPermission);

        if (nativeBridgeAvailable()) {
            refreshNativeCameraPermission();
        } else if (!window.isSecureContext) {
            toggle.disabled = true;
            setState('不可使用', '目前不是 HTTPS 安全連線，瀏覽器禁止使用相機。', 'danger');
        } else if (!navigator.mediaDevices?.getUserMedia) {
            toggle.disabled = true;
            setState('不支援', '此瀏覽器不支援相機存取功能。', 'danger');
        } else {
            setState('待授權', '開啟 Switch 後，GTec Hub 會要求相機權限。');
        }
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize, { once: true });
    else initialize();
}());
