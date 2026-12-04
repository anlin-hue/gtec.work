(function () {
    'use strict';

    const pdfJsModuleUrl = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@6.2.108/legacy/build/pdf.min.mjs';
    const pdfJsWorkerUrl = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@6.2.108/legacy/build/pdf.worker.min.mjs';
    let pdfJsPromise = null;

    function loadPdfJs() {
        if (!pdfJsPromise) {
            pdfJsPromise = import(pdfJsModuleUrl).then(function (pdfjsLib) {
                pdfjsLib.GlobalWorkerOptions.workerSrc = pdfJsWorkerUrl;
                return pdfjsLib;
            });
        }
        return pdfJsPromise;
    }

    function clamp(value, min, max) {
        return Math.min(max, Math.max(min, value));
    }

    function normalizeSearchText(value) {
        return (value || '').replace(/\s+/g, ' ').trim().toLocaleLowerCase();
    }

    async function mount(options) {
        const host = typeof options.host === 'string' ? document.querySelector(options.host) : options.host;
        if (!host) throw new Error('PDF Viewer host not found.');

        // Page Tools are intentionally outside the PDF card/host. Query from the page root,
        // not from host, so every toolbar button is wired regardless of layout placement.
        const root = typeof options.root === 'string'
            ? document.querySelector(options.root)
            : (options.root || document);
        const sourceUrl = options.sourceUrl;

        const pageCanvas = host.querySelector('[data-gtec-pdf-page-canvas]');
        const pageShell = host.querySelector('[data-gtec-pdf-page-shell]');
        const loading = host.querySelector('[data-gtec-pdf-loading]');
        const error = host.querySelector('[data-gtec-pdf-error]');
        const empty = host.querySelector('[data-gtec-pdf-empty]');
        const thumbnailRoot = host.querySelector('[data-gtec-pdf-thumbnails]');
        const thumbnailPane = host.querySelector('[data-gtec-pdf-thumbnail-pane]');
        const viewerScroll = host.querySelector('[data-gtec-pdf-viewer-scroll]');

        const pageCount = root.querySelector('[data-gtec-pdf-page-count]');
        const currentPageInput = root.querySelector('[data-gtec-pdf-current-page]');
        const totalPagesLabel = root.querySelector('[data-gtec-pdf-total-pages]');
        const previousPageButton = root.querySelector('[data-gtec-pdf-page-prev]');
        const nextPageButton = root.querySelector('[data-gtec-pdf-page-next]');
        const firstPageButton = root.querySelector('[data-gtec-pdf-page-first]');
        const lastPageButton = root.querySelector('[data-gtec-pdf-page-last]');
        const zoomLabel = root.querySelector('[data-gtec-pdf-zoom-label]');
        const zoomInButton = root.querySelector('[data-gtec-pdf-zoom-in]');
        const zoomOutButton = root.querySelector('[data-gtec-pdf-zoom-out]');
        const fitWidthButton = root.querySelector('[data-gtec-pdf-fit-width]');
        const fitPageButton = root.querySelector('[data-gtec-pdf-fit-page]');
        const rotateLeftButton = root.querySelector('[data-gtec-pdf-rotate-left]');
        const rotateRightButton = root.querySelector('[data-gtec-pdf-rotate-right]');
        const sidebarButton = root.querySelector('[data-gtec-pdf-sidebar-toggle]');
        const printButton = root.querySelector('[data-gtec-pdf-print]');
        const searchInput = root.querySelector('[data-gtec-pdf-search-input]');
        const searchPreviousButton = root.querySelector('[data-gtec-pdf-search-prev]');
        const searchNextButton = root.querySelector('[data-gtec-pdf-search-next]');
        const searchResultLabel = root.querySelector('[data-gtec-pdf-search-result]');

        let pdfDocument = null;
        let currentPage = 1;
        let customZoom = 0.8;
        let zoomMode = 'custom'; // fit-width | fit-page | custom
        let rotation = 0;
        let currentRenderTask = null;
        let renderSerial = 0;
        let resizeTimer = null;
        let sidebarVisible = window.matchMedia('(min-width: 1024px)').matches;
        let searchTextCache = null;
        let searchMatches = [];
        let searchMatchIndex = -1;
        let isPrinting = false;

        function setBusy(button, busy) {
            if (!button) return;
            button.disabled = busy;
            button.setAttribute('aria-busy', busy ? 'true' : 'false');
        }

        function updateSidebar() {
            if (!thumbnailPane) return;
            thumbnailPane.classList.toggle('hidden', !sidebarVisible);
            if (sidebarButton) {
                sidebarButton.setAttribute('aria-pressed', sidebarVisible ? 'true' : 'false');
                sidebarButton.classList.toggle('kt-btn-primary', sidebarVisible);
                sidebarButton.classList.toggle('kt-btn-outline', !sidebarVisible);
            }
        }

        function updateNavigation() {
            if (!pdfDocument) return;
            if (currentPageInput) {
                currentPageInput.value = String(currentPage);
                currentPageInput.max = String(pdfDocument.numPages);
            }
            if (totalPagesLabel) totalPagesLabel.textContent = `/ ${pdfDocument.numPages}`;
            if (pageCount) pageCount.textContent = `共 ${pdfDocument.numPages} 頁`;
            if (previousPageButton) previousPageButton.disabled = currentPage <= 1;
            if (nextPageButton) nextPageButton.disabled = currentPage >= pdfDocument.numPages;
            if (firstPageButton) firstPageButton.disabled = currentPage <= 1;
            if (lastPageButton) lastPageButton.disabled = currentPage >= pdfDocument.numPages;

            thumbnailRoot?.querySelectorAll('[data-gtec-pdf-thumbnail-page]').forEach(function (item) {
                const active = Number(item.getAttribute('data-gtec-pdf-thumbnail-page')) === currentPage;
                item.classList.toggle('ring-2', active);
                item.classList.toggle('ring-primary', active);
                item.classList.toggle('bg-primary/5', active);
                item.setAttribute('aria-current', active ? 'page' : 'false');
            });
        }

        function updateZoomLabel(scale) {
            if (!zoomLabel) return;
            zoomLabel.textContent = `${Math.round(scale * 100)}%`;
        }

        function getAvailableSize() {
            const width = Math.max(320, (viewerScroll?.clientWidth || host.clientWidth || 960) - 48);
            const height = Math.max(320, (viewerScroll?.clientHeight || window.innerHeight - 300) - 48);
            return { width, height };
        }

        function computeScale(baseViewport) {
            const available = getAvailableSize();
            const fitWidthScale = available.width / baseViewport.width;
            const fitPageScale = Math.min(fitWidthScale, available.height / baseViewport.height);

            if (zoomMode === 'fit-page') return clamp(fitPageScale, 0.15, 4);
            if (zoomMode === 'custom') return clamp(customZoom, 0.25, 4);
            return clamp(fitWidthScale, 0.15, 4);
        }

        async function renderCurrentPage() {
            if (!pdfDocument || !pageCanvas || !pageShell) return;

            const serial = ++renderSerial;
            if (currentRenderTask) {
                try { currentRenderTask.cancel(); } catch (_) { }
                currentRenderTask = null;
            }

            const page = await pdfDocument.getPage(currentPage);
            if (serial !== renderSerial) return;

            const baseViewport = page.getViewport({ scale: 1, rotation });
            const scale = computeScale(baseViewport);
            const displayViewport = page.getViewport({ scale, rotation });
            const deviceScale = Math.min(window.devicePixelRatio || 1, 2);
            const renderViewport = page.getViewport({ scale: scale * deviceScale, rotation });

            pageCanvas.width = Math.floor(renderViewport.width);
            pageCanvas.height = Math.floor(renderViewport.height);
            pageCanvas.style.width = `${Math.floor(displayViewport.width)}px`;
            pageCanvas.style.height = `${Math.floor(displayViewport.height)}px`;
            pageShell.style.width = `${Math.floor(displayViewport.width)}px`;
            pageShell.style.height = `${Math.floor(displayViewport.height)}px`;

            const context = pageCanvas.getContext('2d', { alpha: false });
            currentRenderTask = page.render({ canvasContext: context, viewport: renderViewport });
            try {
                await currentRenderTask.promise;
            } catch (ex) {
                if (ex?.name !== 'RenderingCancelledException') throw ex;
                return;
            } finally {
                currentRenderTask = null;
            }

            updateZoomLabel(scale);
            updateNavigation();
        }

        async function renderThumbnails() {
            if (!pdfDocument || !thumbnailRoot) return;
            thumbnailRoot.innerHTML = '';

            for (let pageNumber = 1; pageNumber <= pdfDocument.numPages; pageNumber += 1) {
                const page = await pdfDocument.getPage(pageNumber);
                const base = page.getViewport({ scale: 1 });
                const scale = Math.min(0.24, 150 / base.width);
                const viewport = page.getViewport({ scale });

                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'w-full rounded-lg border border-border bg-background p-2 text-start transition hover:bg-muted/60';
                button.setAttribute('data-gtec-pdf-thumbnail-page', String(pageNumber));
                button.setAttribute('aria-label', `前往第 ${pageNumber} 頁`);

                const canvas = document.createElement('canvas');
                canvas.width = Math.floor(viewport.width);
                canvas.height = Math.floor(viewport.height);
                canvas.className = 'mx-auto block max-w-full bg-white shadow-sm';
                button.appendChild(canvas);

                const label = document.createElement('div');
                label.className = 'mt-2 text-center text-xs text-secondary-foreground';
                label.textContent = `第 ${pageNumber} 頁`;
                button.appendChild(label);

                button.addEventListener('click', async function () {
                    currentPage = pageNumber;
                    await renderCurrentPage();
                    viewerScroll?.scrollTo({ top: 0, behavior: 'smooth' });
                });

                thumbnailRoot.appendChild(button);
                const context = canvas.getContext('2d', { alpha: false });
                await page.render({ canvasContext: context, viewport }).promise;
            }

            updateNavigation();
        }

        async function goToPage(pageNumber) {
            if (!pdfDocument) return;
            const parsed = Number.parseInt(pageNumber, 10);
            if (!Number.isFinite(parsed)) {
                updateNavigation();
                return;
            }
            currentPage = clamp(parsed, 1, pdfDocument.numPages);
            await renderCurrentPage();
            viewerScroll?.scrollTo({ top: 0, behavior: 'smooth' });
        }

        async function setCustomZoom(nextZoom) {
            zoomMode = 'custom';
            customZoom = clamp(nextZoom, 0.25, 4);
            await renderCurrentPage();
        }

        async function buildSearchCache() {
            if (searchTextCache || !pdfDocument) return;
            searchTextCache = [];
            for (let pageNumber = 1; pageNumber <= pdfDocument.numPages; pageNumber += 1) {
                const page = await pdfDocument.getPage(pageNumber);
                const content = await page.getTextContent();
                searchTextCache.push(normalizeSearchText(content.items.map(function (item) { return item.str || ''; }).join(' ')));
            }
        }

        async function performSearch(direction) {
            if (!pdfDocument || !searchInput) return;
            const query = normalizeSearchText(searchInput.value);
            if (!query) {
                searchMatches = [];
                searchMatchIndex = -1;
                if (searchResultLabel) searchResultLabel.textContent = '';
                return;
            }

            await buildSearchCache();
            const isSameQuery = searchInput.dataset.lastQuery === query;
            if (!isSameQuery) {
                searchInput.dataset.lastQuery = query;
                searchMatches = [];
                searchTextCache.forEach(function (text, index) {
                    if (text.includes(query)) searchMatches.push(index + 1);
                });
                searchMatchIndex = searchMatches.length ? 0 : -1;
            } else if (searchMatches.length) {
                searchMatchIndex = (searchMatchIndex + direction + searchMatches.length) % searchMatches.length;
            }

            if (!searchMatches.length) {
                if (searchResultLabel) searchResultLabel.textContent = '找不到';
                return;
            }

            if (searchResultLabel) searchResultLabel.textContent = `${searchMatchIndex + 1} / ${searchMatches.length}`;
            await goToPage(searchMatches[searchMatchIndex]);
        }

        async function renderPrintPages() {
            if (!pdfDocument) return null;
            let printRoot = document.querySelector('[data-gtec-pdf-print-root]');
            if (!printRoot) {
                printRoot = document.createElement('div');
                printRoot.setAttribute('data-gtec-pdf-print-root', '');
                printRoot.className = 'gtec-pdf-print-root';
                document.body.appendChild(printRoot);
            }
            printRoot.innerHTML = '';

            for (let pageNumber = 1; pageNumber <= pdfDocument.numPages; pageNumber += 1) {
                const page = await pdfDocument.getPage(pageNumber);
                const base = page.getViewport({ scale: 1, rotation: 0 });
                // 144 CSS-like pixels per inch equivalent is enough for office printing while avoiding huge memory use.
                const scale = clamp(144 / 72, 1.5, 2);
                const viewport = page.getViewport({ scale, rotation: 0 });
                const canvas = document.createElement('canvas');
                canvas.width = Math.floor(viewport.width);
                canvas.height = Math.floor(viewport.height);
                canvas.className = 'gtec-pdf-print-page';
                printRoot.appendChild(canvas);
                const context = canvas.getContext('2d', { alpha: false });
                await page.render({ canvasContext: context, viewport }).promise;
            }
            return printRoot;
        }

        async function printDocument() {
            if (!pdfDocument || isPrinting) return;
            isPrinting = true;
            setBusy(printButton, true);
            try {
                await renderPrintPages();
                window.requestAnimationFrame(function () {
                    window.print();
                    window.setTimeout(function () {
                        document.querySelector('[data-gtec-pdf-print-root]')?.remove();
                    }, 1000);
                });
            } catch (ex) {
                window.alert(`PDF 列印準備失敗：${ex?.message || '未知錯誤'}`);
            } finally {
                isPrinting = false;
                setBusy(printButton, false);
            }
        }

        function bindEvents() {
            zoomInButton?.addEventListener('click', async function () {
                const next = zoomMode === 'custom' ? customZoom + 0.25 : 1.25;
                await setCustomZoom(next);
            });
            zoomOutButton?.addEventListener('click', async function () {
                const next = zoomMode === 'custom' ? customZoom - 0.25 : 0.75;
                await setCustomZoom(next);
            });
            fitWidthButton?.addEventListener('click', async function () {
                zoomMode = 'fit-width';
                await renderCurrentPage();
            });
            fitPageButton?.addEventListener('click', async function () {
                zoomMode = 'fit-page';
                await renderCurrentPage();
            });
            rotateLeftButton?.addEventListener('click', async function () {
                rotation = (rotation + 270) % 360;
                await renderCurrentPage();
            });
            rotateRightButton?.addEventListener('click', async function () {
                rotation = (rotation + 90) % 360;
                await renderCurrentPage();
            });
            previousPageButton?.addEventListener('click', function () { goToPage(currentPage - 1); });
            nextPageButton?.addEventListener('click', function () { goToPage(currentPage + 1); });
            firstPageButton?.addEventListener('click', function () { goToPage(1); });
            lastPageButton?.addEventListener('click', function () { if (pdfDocument) goToPage(pdfDocument.numPages); });
            currentPageInput?.addEventListener('change', function () { goToPage(currentPageInput.value); });
            currentPageInput?.addEventListener('keydown', function (event) {
                if (event.key === 'Enter') {
                    event.preventDefault();
                    goToPage(currentPageInput.value);
                }
            });
            sidebarButton?.addEventListener('click', function () {
                sidebarVisible = !sidebarVisible;
                updateSidebar();
                window.setTimeout(renderCurrentPage, 50);
            });
            printButton?.addEventListener('click', printDocument);
            searchNextButton?.addEventListener('click', function () { performSearch(1); });
            searchPreviousButton?.addEventListener('click', function () { performSearch(-1); });
            searchInput?.addEventListener('keydown', function (event) {
                if (event.key === 'Enter') {
                    event.preventDefault();
                    performSearch(event.shiftKey ? -1 : 1);
                }
                if (event.key === 'Escape') {
                    searchInput.value = '';
                    searchInput.dataset.lastQuery = '';
                    searchMatches = [];
                    searchMatchIndex = -1;
                    if (searchResultLabel) searchResultLabel.textContent = '';
                }
            });

            window.addEventListener('resize', function () {
                window.clearTimeout(resizeTimer);
                resizeTimer = window.setTimeout(function () {
                    if (zoomMode !== 'custom') renderCurrentPage();
                }, 150);
            });

            document.addEventListener('keydown', function (event) {
                if (event.target && /input|textarea|select/i.test(event.target.tagName)) return;
                if (event.key === 'PageUp' || event.key === 'ArrowLeft') {
                    event.preventDefault();
                    goToPage(currentPage - 1);
                } else if (event.key === 'PageDown' || event.key === 'ArrowRight') {
                    event.preventDefault();
                    goToPage(currentPage + 1);
                }
            });
        }

        async function load() {
            try {
                loading?.classList.remove('hidden');
                error?.classList.add('hidden');
                empty?.classList.add('hidden');

                const response = await fetch(sourceUrl, { credentials: 'same-origin', cache: 'no-store' });
                if (!response.ok) throw new Error(`HTTP ${response.status}`);
                const contentType = (response.headers.get('content-type') || '').toLowerCase();
                if (!contentType.includes('application/pdf')) throw new Error('來源不是 PDF 文件。');

                const data = new Uint8Array(await response.arrayBuffer());
                const pdfjsLib = await loadPdfJs();
                pdfDocument = await pdfjsLib.getDocument({ data }).promise;
                if (!pdfDocument.numPages) {
                    empty?.classList.remove('hidden');
                    loading?.classList.add('hidden');
                    return;
                }

                updateSidebar();
                updateNavigation();
                await renderCurrentPage();
                loading?.classList.add('hidden');
                // Thumbnails are secondary; render after the first page is visible.
                window.setTimeout(function () { renderThumbnails().catch(function () { }); }, 0);
            } catch (ex) {
                loading?.classList.add('hidden');
                if (error) {
                    error.classList.remove('hidden');
                    const text = error.querySelector('[data-gtec-pdf-error-text]');
                    if (text) text.textContent = `PDF 預覽失敗：${ex?.message || '未知錯誤'}`;
                }
            }
        }

        bindEvents();
        await load();
    }

    window.GTecPdfViewer = { mount };
})();
