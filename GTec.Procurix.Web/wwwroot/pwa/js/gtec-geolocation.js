(function () {
    'use strict';

    var requestInProgress = false;

    function byId(id) { return document.getElementById(id); }
    function setHidden(element, hidden) { if (element) element.hidden = hidden; }

    function setBadge(text, tone) {
        var badge = byId('location-status-badge');
        if (!badge) return;
        badge.textContent = text;
        badge.className = 'kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline';
        if (tone === 'success') badge.classList.add('kt-badge-success');
        else if (tone === 'warning') badge.classList.add('kt-badge-warning');
        else if (tone === 'danger') badge.classList.add('kt-badge-destructive');
    }

    function setState(state, message, tone) {
        setBadge(state, tone);
        var messageElement = byId('location-message');
        if (messageElement) messageElement.textContent = message;
    }

    function setSwitch(checked, disabled) {
        var input = byId('location-permission-switch');
        if (!input) return;
        input.checked = !!checked;
        input.disabled = !!disabled;
    }

    function setValue(id, value) {
        var element = byId(id);
        if (element) element.textContent = value;
    }

    function formatNullable(value, formatter) {
        return value === null || value === undefined ? '不支援／無法取得' : formatter(value);
    }

    function finishRequest() {
        requestInProgress = false;
        setSwitch(true, false);
    }

    function renderPosition(position) {
        var coords = position.coords;
        setValue('location-latitude', coords.latitude.toFixed(6));
        setValue('location-longitude', coords.longitude.toFixed(6));
        setValue('location-accuracy', Math.round(coords.accuracy) + ' 公尺');
        setValue('location-altitude', formatNullable(coords.altitude, function (value) { return value.toFixed(1) + ' 公尺'; }));
        setValue('location-altitude-accuracy', formatNullable(coords.altitudeAccuracy, function (value) { return Math.round(value) + ' 公尺'; }));
        setValue('location-speed', formatNullable(coords.speed, function (value) { return (value * 3.6).toFixed(1) + ' km/h'; }));
        setValue('location-heading', formatNullable(coords.heading, function (value) { return Math.round(value) + '°'; }));
        setValue('location-time', new Date(position.timestamp).toLocaleString('zh-TW', { hour12: false }));
        setHidden(byId('location-detail'), false);
        setHidden(byId('location-info-list'), false);

        var mapLink = byId('open-location-map');
        if (mapLink) {
            mapLink.href = 'https://www.google.com/maps?q=' + encodeURIComponent(coords.latitude + ',' + coords.longitude);
            setHidden(mapLink, false);
        }

        setState('已允許', '定位成功，目前精度約 ' + Math.round(coords.accuracy) + ' 公尺。', 'success');
        setSwitch(true, false);
    }

    function getErrorMessage(error) {
        if (!error) return '定位失敗，瀏覽器沒有提供錯誤資訊。';
        switch (error.code) {
            case 1: return '位置權限已被拒絕或封鎖，請到瀏覽器網站設定將「位置」改為允許。';
            case 2: return '目前無法取得位置，請確認手機系統定位功能已開啟。';
            case 3: return '定位逾時，請移至較開放的位置後重新嘗試。';
            default: return '定位失敗：' + (error.message || '未知錯誤');
        }
    }

    function requestLocation() {
        if (requestInProgress) return;

        if (window.gtecNative?.isAvailable?.() && window.gtecNative?.isPreferred?.()) {
            requestInProgress = true;
            setSwitch(true, true);
            setState('要求權限', '正在透過 GTec Mobile App 取得原生 GPS 位置。', 'warning');
            window.gtecNative.getLocation().then(function (location) {
                finishRequest();
                renderPosition({
                    coords: {
                        latitude: Number(location.latitude),
                        longitude: Number(location.longitude),
                        accuracy: Number(location.accuracy || 0),
                        altitude: null,
                        altitudeAccuracy: null,
                        speed: null,
                        heading: null
                    },
                    timestamp: location.timestamp ? Date.parse(location.timestamp) : Date.now()
                });
                setState('MAUI GPS', '已透過 GTec Mobile App 原生定位取得位置。', 'success');
            }).catch(function (error) {
                requestInProgress = false;
                setSwitch(false, false);
                setState('未允許', error?.message || 'MAUI 原生定位失敗。', 'danger');
            });
            return;
        }

        if (!window.isSecureContext) {
            setSwitch(false, true);
            setState('不可使用', '目前不是 HTTPS 安全連線，瀏覽器禁止使用 GPS。', 'danger');
            return;
        }
        if (!navigator.geolocation) {
            setSwitch(false, true);
            setState('不支援', '此瀏覽器不支援 Geolocation API。', 'danger');
            return;
        }

        requestInProgress = true;
        setSwitch(true, true);
        setState('要求權限', '正在要求位置權限並取得目前位置。', 'warning');

        navigator.geolocation.getCurrentPosition(
            function (position) {
                finishRequest();
                renderPosition(position);
            },
            function (error) {
                requestInProgress = false;
                setSwitch(false, false);
                setState('未允許', getErrorMessage(error), 'danger');
            },
            { enableHighAccuracy: true, timeout: 30000, maximumAge: 0 }
        );
    }

    function initializePermissionStatus() {
        if (window.gtecNative?.isAvailable?.() && window.gtecNative?.isPreferred?.()) {
            setSwitch(false, true);
            setState('MAUI 檢查中', '正在讀取 Android GPS 權限。');
            window.gtecNative.getPermissionStatus().then(function (permissions) {
                var granted = String(permissions?.location || '').toLowerCase() === 'granted';
                setSwitch(granted, false);
                setState(granted ? 'MAUI 已允許' : 'MAUI 待授權',
                    granted ? 'GTec Hub Mobile 已取得 Android GPS 權限。' : '開啟 Switch 後，由 GTec Hub Mobile 要求 Android GPS 權限。',
                    granted ? 'success' : undefined);
            }).catch(function (error) {
                setSwitch(false, false);
                setState('MAUI 權限檢查失敗', error?.message || '無法讀取 Android GPS 權限。', 'danger');
            });
            return;
        }

        if (!window.isSecureContext || !navigator.geolocation) {
            requestLocation();
            return;
        }

        setState('待授權', '開啟 Switch 後，GTec Hub 會要求位置權限。');

        if (!navigator.permissions || !navigator.permissions.query) return;
        navigator.permissions.query({ name: 'geolocation' }).then(function (permission) {
            function refresh() {
                if (permission.state === 'granted') {
                    setSwitch(true, false);
                    setState('已允許', '位置權限已允許；可使用「重新定位」更新位置。', 'success');
                    setHidden(byId('location-detail'), false);
                } else if (permission.state === 'denied') {
                    setSwitch(false, false);
                    setState('已封鎖', '位置權限已被封鎖，請至瀏覽器網站設定調整。', 'danger');
                } else {
                    setSwitch(false, false);
                    setState('待授權', '開啟 Switch 後，GTec Hub 會要求位置權限。');
                }
            }
            refresh();
            permission.addEventListener?.('change', refresh);
        }).catch(function () { });
    }

    function initialize() {
        var toggle = byId('location-permission-switch');
        var refresh = byId('get-current-location');
        if (!toggle) return;

        toggle.addEventListener('change', function () {
            if (toggle.checked) requestLocation();
            else {
                // Web API 不允許網站自行撤銷已授權的 GPS 權限。
                if (navigator.permissions?.query) {
                    navigator.permissions.query({ name: 'geolocation' }).then(function (permission) {
                        if (permission.state === 'granted') {
                            setSwitch(true, false);
                            setState('已允許', 'GPS 權限需由瀏覽器／系統設定撤銷。', 'success');
                        }
                    }).catch(function () { setSwitch(false, false); });
                }
            }
        });
        refresh?.addEventListener('click', requestLocation);
        window.addEventListener('gtec:native-ready', initializePermissionStatus);
        window.addEventListener('gtec:native-preference-changed', initializePermissionStatus);
        initializePermissionStatus();
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize, { once: true });
    else initialize();
}());
