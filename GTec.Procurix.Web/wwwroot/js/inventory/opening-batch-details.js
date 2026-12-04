(() => {
    const links = [...document.querySelectorAll('[data-gtec-page-sidebar-shell] [data-kt-scrollspy-anchor]')];
    const sections = links.map(link => document.querySelector(link.hash));
    if (!sections.length || sections.some(section => !section)) return;

    function updateAnchorOffsets() {
        // Match SingleReceive's KTUI offsets when the last section is shorter than the viewport.
        const inset = parseFloat(getComputedStyle(sections[0]).scrollMarginTop);
        const root = document.scrollingElement;
        const maxScroll = root.scrollHeight - root.clientHeight;
        const first = Math.max(0, sections[0].offsetTop - inset);
        const last = sections.at(-1).offsetTop - inset;
        const start = Math.min(first, maxScroll);
        const ratio = last > start ? Math.min(1, (maxScroll - start) / (last - start)) : 1;

        sections.forEach((section, index) => {
            const destination = Math.floor(start + Math.max(0, section.offsetTop - inset - start) * ratio);
            links[index].dataset.ktScrollspyAnchorOffset = section.offsetTop - destination;
        });
    }

    new ResizeObserver(updateAnchorOffsets).observe(document.body);
    window.addEventListener('resize', updateAnchorOffsets);
    updateAnchorOffsets();
})();
