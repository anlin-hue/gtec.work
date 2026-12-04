(() => {
    const root = document.querySelector('[data-tutorial-framework-execution="true"]');
    const hint = document.querySelector('[data-tutorial-hint]');
    const ring = document.querySelector('[data-tutorial-target-ring]');
    const mappingNode = document.querySelector('[data-tutorial-framework-targets]');
    if (!root || !hint || !ring || !mappingNode || root.dataset.tutorialFrameworkInitialized === 'true') return;
    root.dataset.tutorialFrameworkInitialized = 'true';

    let mappings = {};
    try { mappings = JSON.parse(mappingNode.textContent || '{}'); } catch { return; }

    let activeTarget = null;
    let activeCandidate = null;
    let currentStep = root.dataset.tutorialStepCode || '';
    let suppressedStep = null;
    let recheckTimer = null;
    let coachmarkHideTimer = null;
    let transitionTimer = null;
    let autoHiddenTarget = null;
    const displayMs = 6000;
    const hintTitle = hint.querySelector('[data-tutorial-hint-title]');
    const hintText = hint.querySelector('[data-tutorial-hint-text]');
    const nextActionNode = root.querySelector('[data-tutorial-next-action] span');

    const visible = element => !!element
        && !element.classList.contains('hidden')
        && element.getClientRects().length > 0
        && getComputedStyle(element).visibility !== 'hidden';
    const modalOpen = () => !!document.querySelector('.kt-modal.open');
    const value = (object, camel, pascal, fallback = null) => object?.[camel] ?? object?.[pascal] ?? fallback;
    const candidatesFor = map => value(map, 'candidates', 'Candidates', []);
    const titleFor = map => value(map, 'title', 'Title', '');
    const textFor = map => value(map, 'text', 'Text', '');

    function findTarget(step) {
        const map = mappings[step];
        if (!map) return { map:null, candidate:null, target:null };
        for (const candidate of candidatesFor(map)) {
            const selector = value(candidate, 'selector', 'Selector', '');
            if (!selector) continue;
            const target = Array.from(document.querySelectorAll(selector)).find(visible);
            if (target) return { map, candidate, target };
        }
        return { map, candidate:null, target:null };
    }

    function cancelTimers() {
        if (coachmarkHideTimer) window.clearTimeout(coachmarkHideTimer);
        if (transitionTimer) window.clearTimeout(transitionTimer);
        coachmarkHideTimer = null;
        transitionTimer = null;
    }

    function hideCoachmark(markAutoHidden = false) {
        cancelTimers();
        if (markAutoHidden && activeTarget) autoHiddenTarget = activeTarget;
        hint.classList.add('is-hiding');
        ring.classList.add('is-hiding');
        transitionTimer = window.setTimeout(() => {
            hint.classList.add('hidden');
            ring.classList.add('hidden');
            hint.classList.remove('is-hiding');
            ring.classList.remove('is-hiding');
            transitionTimer = null;
        }, 180);
    }

    function clearVisuals() {
        cancelTimers();
        activeTarget = null;
        activeCandidate = null;
        ring.classList.add('hidden');
        hint.classList.add('hidden');
        hint.classList.remove('is-hiding');
        ring.classList.remove('is-hiding');
    }

    function positionVisuals() {
        if (!activeTarget || !visible(activeTarget) || ring.classList.contains('hidden')) return;
        const rect = activeTarget.getBoundingClientRect();
        const ringGap = 4;
        ring.style.left = `${Math.max(0, rect.left - ringGap)}px`;
        ring.style.top = `${Math.max(0, rect.top - ringGap)}px`;
        ring.style.width = `${Math.max(1, rect.width + ringGap * 2)}px`;
        ring.style.height = `${Math.max(1, rect.height + ringGap * 2)}px`;
        if (hint.classList.contains('hidden')) return;

        const gap = 10, margin = 12;
        const width = Math.min(300, window.innerWidth - 24);
        hint.style.width = `${width}px`;
        const height = hint.offsetHeight || 88;
        let left = rect.left - width - gap;
        let top = rect.top;
        if (left < margin) left = rect.right + gap;
        if (left + width > window.innerWidth - margin) left = Math.max(margin, window.innerWidth - width - margin);
        if (top + height > window.innerHeight - margin) top = Math.max(margin, window.innerHeight - height - margin);
        hint.style.left = `${left}px`;
        hint.style.top = `${top}px`;
    }

    function showCoachmark(force = false, shouldScroll = false) {
        if (!activeTarget || !visible(activeTarget)) return;
        if (!force && autoHiddenTarget === activeTarget) return;
        cancelTimers();
        hint.classList.remove('hidden', 'is-hiding');
        ring.classList.remove('hidden', 'is-hiding');
        if (shouldScroll) activeTarget.scrollIntoView({ behavior:'smooth', block:'center', inline:'nearest' });
        window.setTimeout(positionVisuals, shouldScroll ? 300 : 0);
        // Framework rule: Hint and target ring always dismiss together after six seconds.
        coachmarkHideTimer = window.setTimeout(() => hideCoachmark(true), displayMs);
    }

    function applyCoachmark(step, shouldScroll = false, force = false) {
        const previousTarget = activeTarget;
        clearVisuals();
        if (!step || suppressedStep === step || modalOpen()) return;
        const result = findTarget(step);
        if (!result.map) return;
        const mapTitle = titleFor(result.map);
        if (nextActionNode) nextActionNode.textContent = result.target
            ? `下一步：${mapTitle}`
            : `下一步：${mapTitle}（目前頁面尚未出現操作目標）`;
        if (!result.target) return;

        activeTarget = result.target;
        activeCandidate = result.candidate;
        if (previousTarget !== activeTarget) autoHiddenTarget = null;
        if (hintTitle) hintTitle.textContent = value(activeCandidate, 'title', 'Title') || mapTitle;
        if (hintText) hintText.textContent = value(activeCandidate, 'text', 'Text') || textFor(result.map);
        showCoachmark(force, shouldScroll);
    }

    function scheduleRecheck(delay = 120) {
        if (recheckTimer) window.clearTimeout(recheckTimer);
        recheckTimer = window.setTimeout(() => applyCoachmark(currentStep, false), delay);
    }

    root.querySelector('[data-tutorial-show-hint]')?.addEventListener('click', () => {
        autoHiddenTarget = null;
        applyCoachmark(currentStep, false, true);
    });

    document.addEventListener('click', event => {
        if (!root.isConnected) return;
        const clicked = event.target instanceof Element ? event.target : null;
        if (!clicked || !activeTarget || !(clicked === activeTarget || activeTarget.contains(clicked))) return;

        const recheckMs = Number(value(activeCandidate, 'recheckAfterClickMs', 'RecheckAfterClickMs', 0)) || 0;
        const suppress = value(activeCandidate, 'suppressUntilStepChange', 'SuppressUntilStepChange', false) === true;
        clearVisuals();
        if (suppress) suppressedStep = currentStep;
        else if (recheckMs > 0) scheduleRecheck(recheckMs);
    }, true);

    document.addEventListener('show', event => {
        const element = event.target instanceof Element ? event.target : null;
        if (element?.matches('.kt-modal')) clearVisuals();
    }, true);
    document.addEventListener('shown', event => {
        const element = event.target instanceof Element ? event.target : null;
        if (element?.matches('.kt-modal')) { clearVisuals(); return; }
        if (element?.matches('[data-kt-drawer="true"]')) scheduleRecheck(150);
    }, true);
    document.addEventListener('hidden', event => {
        const element = event.target instanceof Element ? event.target : null;
        if (element?.matches('.kt-modal')) { suppressedStep = null; scheduleRecheck(180); }
        else if (element?.matches('[data-kt-drawer="true"]')) scheduleRecheck(180);
    }, true);

    document.addEventListener('tutorial-framework-ui-refresh', () => { suppressedStep = null; scheduleRecheck(100); });

    const observer = new MutationObserver(() => {
        if (modalOpen()) { clearVisuals(); return; }
        scheduleRecheck(120);
    });
    observer.observe(document.body, { childList:true, subtree:true, attributes:true, attributeFilter:['hidden','aria-expanded','class','style'] });

    async function refreshContext() {
        const url = root.dataset.tutorialActiveContextUrl;
        if (!url) return;
        try {
            const response = await fetch(url, { headers:{ 'X-Requested-With':'XMLHttpRequest' }, cache:'no-store' });
            if (response.status === 204 || !response.ok) return;
            const data = await response.json();
            if (!data || !data.stepCode) return;
            const changed = data.stepCode !== currentStep;
            if (changed) { suppressedStep = null; autoHiddenTarget = null; }
            currentStep = data.stepCode;
            root.dataset.tutorialStepCode = data.stepCode;
            const scenario = root.querySelector('[data-tutorial-scenario]');
            const session = root.querySelector('[data-tutorial-session]');
            const step = root.querySelector('[data-tutorial-step]');
            const instruction = root.querySelector('[data-tutorial-instruction]');
            const expected = root.querySelector('[data-tutorial-expected]');
            if (scenario) scenario.textContent = `${data.scenarioCode} ${data.scenarioName}`;
            if (session) session.textContent = `${data.sessionNo} · ${data.progressPercent}%`;
            if (step) step.textContent = `Step ${String(data.stepNo).padStart(2,'0')} · ${data.stepTitle}`;
            if (instruction) instruction.textContent = data.instruction || '';
            if (expected) expected.textContent = data.expectedResult || '';
            if (changed) applyCoachmark(currentStep, true, true);
        } catch { /* Tutorial Framework UI failure must never block business UI. */ }
    }

    applyCoachmark(currentStep, true, true);
    window.addEventListener('resize', positionVisuals, { passive:true });
    window.addEventListener('scroll', positionVisuals, { passive:true, capture:true });
    window.setInterval(refreshContext, 2500);
})();
