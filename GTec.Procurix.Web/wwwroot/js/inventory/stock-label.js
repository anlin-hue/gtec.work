(() => {
    const target = document.getElementById('stock-qr');
    const print = document.getElementById('stock-label-print');
    if (!target || !print) return;
    try {
        new ZXingBrowser.BrowserQRCodeSvgWriter().writeToDom(target, target.dataset.code, 240, 240);
        print.disabled = false;
        print.addEventListener('click', () => window.print());
    } catch {
        target.textContent = target.dataset.error;
    }
})();
