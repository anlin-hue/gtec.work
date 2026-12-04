(function () {
    'use strict';

    function isNative() {
        // 070：只要是在 MAUI Host 內就一律走 Native Bridge。
        // 不再受 gtec.native.preferred 影響，避免 MAUI WebView 因偏好值為 false
        // 而誤走瀏覽器 download/window.open，造成 HyperOS 點擊後沒有任何動作。
        return !!window.gtecNative?.isAvailable?.();
    }

    function isWindows() {
        const platform = navigator.userAgentData?.platform || navigator.platform || '';
        return /windows/i.test(platform) || /windows/i.test(navigator.userAgent || '');
    }

    async function copyText(text) {
        if (navigator.clipboard?.writeText && window.isSecureContext) {
            await navigator.clipboard.writeText(text);
            return;
        }
        const textarea = document.createElement('textarea');
        textarea.value = text;
        textarea.setAttribute('readonly', '');
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        textarea.style.pointerEvents = 'none';
        document.body.appendChild(textarea);
        textarea.select();
        const copied = document.execCommand('copy');
        textarea.remove();
        if (!copied) throw new Error('Clipboard copy failed.');
    }

    function toDownloadUrl(shareUrl) {
        const url = new URL(shareUrl, window.location.origin);
        url.pathname = url.pathname.replace(/\/$/, '') + '/download';
        return url.href;
    }

    async function shareUrl(options) {
        const title = options?.title || document.title;
        const text = options?.text || '';
        const url = options?.url || window.location.href;

        if (isNative()) {
            return window.gtecNative.shareText(text, title, url);
        }

        if (isWindows()) {
            await copyText(url);
            return { copied: true, reason: 'windows' };
        }

        const shareData = { title, text, url };
        if (typeof navigator.share === 'function' &&
            (typeof navigator.canShare !== 'function' || navigator.canShare(shareData))) {
            return navigator.share(shareData);
        }

        await copyText(url);
        return { copied: true };
    }

    async function shareExternalFile(options) {
        const externalShareUrl = options?.shareUrl;
        if (!externalShareUrl) throw new Error('缺少附件分享網址。');

        if (isNative()) {
            return window.gtecNative.shareRemoteFile({
                url: toDownloadUrl(externalShareUrl),
                fileName: options?.fileName || 'attachment',
                contentType: options?.contentType || 'application/octet-stream',
                title: options?.title || options?.fileName || '分享附件'
            });
        }

        return shareUrl({
            title: options?.title || options?.fileName || '分享附件',
            text: options?.text || `附件：${options?.fileName || 'attachment'}`,
            url: externalShareUrl
        });
    }

    async function saveExternalFile(options) {
        const shareUrl = options?.shareUrl;
        if (!shareUrl) throw new Error('缺少附件分享網址。');

        if (isNative()) {
            return window.gtecNative.saveRemoteFile({
                url: toDownloadUrl(shareUrl),
                fileName: options?.fileName || 'attachment',
                contentType: options?.contentType || 'application/octet-stream',
                title: options?.title || '儲存檔案'
            });
        }

        const link = document.createElement('a');
        link.href = toDownloadUrl(shareUrl);
        link.download = options?.fileName || '';
        link.rel = 'noopener';
        document.body.appendChild(link);
        link.click();
        link.remove();
        return { started: true };
    }

    async function openExternalFile(options) {
        const shareUrl = options?.shareUrl;
        if (!shareUrl) throw new Error('缺少附件分享網址。');

        if (isNative()) {
            return window.gtecNative.openRemoteFile({
                url: toDownloadUrl(shareUrl),
                fileName: options?.fileName || 'attachment',
                contentType: options?.contentType || 'application/octet-stream',
                title: options?.title || '開啟檔案'
            });
        }

        window.open(toDownloadUrl(shareUrl), '_blank', 'noopener,noreferrer');
        return { opened: true };
    }

    window.gtecShare = {
        isNative,
        copyText,
        shareUrl,
        shareExternalFile,
        saveExternalFile,
        openExternalFile,
        toDownloadUrl
    };
}());
