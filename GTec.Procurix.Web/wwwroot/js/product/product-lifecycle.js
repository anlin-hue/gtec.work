(() => {
    const form = document.querySelector('[data-lifecycle-form]');
    form?.addEventListener('submit', event => {
        const button = form.querySelector('button[type="submit"]');
        if (button.disabled) {
            event.preventDefault();
            return;
        }
        button.disabled = true;
    });
})();
