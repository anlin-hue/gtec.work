(() => {
    'use strict';

    const dialog = document.getElementById('master-photo-preview');
    if (!dialog) return;

    const image = dialog.querySelector('[data-preview-image]');
    const close = dialog.querySelector('[data-kt-modal-dismiss]');
    let opener;

    document.addEventListener('click', event => {
        const trigger = event.target.closest('[data-preview-photo]');
        if (!trigger) return;

        const modal = window.KTModal?.getOrCreateInstance(dialog);
        if (!modal) return;

        opener = trigger;
        image.src = trigger.dataset.previewPhoto;
        modal.show();
    });

    dialog.addEventListener('shown', () => close.focus());
    dialog.addEventListener('hidden', () => {
        image.removeAttribute('src');
        opener?.focus({ preventScroll: true });
        opener = null;
    });
})();
