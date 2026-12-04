(() => {
    'use strict';

    const showToast = (type, message) => {
        window.gtecShowToast?.({ type, message });
    };

    document.addEventListener('click', async (event) => {
        const button = event.target.closest('[data-pwa-announcement-share="true"]');
        if (!button) return;

        const shareUrl = new URL(button.dataset.shareUrl || window.location.href, window.location.origin).href;
        const title = button.dataset.shareTitle || document.title;

        try {
            if (!window.gtecShare?.shareUrl) {
                throw new Error('分享模組尚未載入。');
            }

            const result = await window.gtecShare.shareUrl({
                title,
                text: title,
                url: shareUrl
            });
            if (result?.copied) {
                showToast('info', '公告連結已複製。');
            }
        } catch (error) {
            if (error?.name === 'AbortError') return;

            try {
                await window.gtecShare?.copyText?.(shareUrl);
                showToast('info', '無法開啟系統分享，公告連結已複製。');
            } catch {
                showToast('destructive', '無法分享或複製公告連結，請稍後再試。');
            }
        }
    });
})();
