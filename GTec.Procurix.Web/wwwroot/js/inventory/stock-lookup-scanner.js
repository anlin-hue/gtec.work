// One ZXing adapter shared by the existing detail scanner and the PWA search input.
window.GTecStockLookupScanner = {
    start(videoId, onCode) {
        const Reader = ZXingBrowser.BrowserMultiFormatReader || ZXingBrowser.BrowserQRCodeReader;
        const reader = new Reader();
        return reader.decodeFromVideoDevice(undefined, videoId, (result, error, controls) => {
            if (result) onCode(result.getText().trim(), controls);
        });
    }
};
