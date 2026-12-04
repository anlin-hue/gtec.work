(() => {
    const configElement = document.getElementById('gtec-production-testing');
    if (!configElement) return;
    const config = JSON.parse(configElement.textContent);
    const applies = raw => {
        const url = new URL(raw, location.href);
        if (url.origin !== location.origin) return false;
        return /^\/test(?:\/|$)/i.test(url.pathname) || /^\/Project\/(AgentApiLab|ProjectModuleLab)\//i.test(url.pathname)
            || /^\/Home\/(StorageUpload|StorageDelete|AiApiTest|GenerateProcurementEndToEndLab|SetProcurementEndToEndLabPoolEnabled|RandomProcurementEndToEndLab|PreviewProcurementEndToEndLabPdf)\/?$/i.test(url.pathname)
            || /^\/Admin\/AiProviders\/Test\/?$/i.test(url.pathname);
    };
    const originalFetch = window.fetch.bind(window);
    window.fetch = (input, options = {}) => {
        const request = input instanceof Request ? input : null;
        const method = (options.method || request?.method || 'GET').toUpperCase();
        if (!['GET', 'HEAD', 'OPTIONS'].includes(method) && applies(request?.url || input)) {
            const formConfirmed = options.body instanceof FormData && options.body.get("ProductionConfirmed") === "true";
            if (!formConfirmed && !window.confirm(config.confirmation)) return Promise.reject(new Error(config.confirmation));
            const headers = new Headers(options.headers || request?.headers);
            headers.set('X-GTec-Production-Confirmed', 'true');
            options = { ...options, headers };
        }
        return originalFetch(input, options);
    };
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || (form.method || 'GET').toUpperCase() === 'GET' || !applies(form.action)) return;
        if (!window.confirm(config.confirmation)) { event.preventDefault(); event.stopImmediatePropagation(); return; }
        let input = form.querySelector('[name="ProductionConfirmed"]');
        if (!input) { input = document.createElement('input'); input.type = 'hidden'; input.name = 'ProductionConfirmed'; form.appendChild(input); }
        input.value = 'true';
    }, true);
})();
