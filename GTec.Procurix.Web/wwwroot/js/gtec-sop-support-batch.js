// VERSION 659 / R02: Metronic file-upload DOM/CSS; pending files submit together.
// Match the existing Project inline upload integration. Do not enable KTDropzone's
// per-file processQueue/form AJAX handlers: this command owns one atomic batch POST.
(function () {
    'use strict';
    const input = document.getElementById('sop_batch_files');
    if (!input) return;
    const form = document.getElementById('sop_batch_form');
    const zone = document.getElementById('sop_batch_dropzone');
    const browse = document.getElementById('sop_batch_browse');
    const list = document.getElementById('sop_batch_file_list');
    const previews = document.getElementById('sop_batch_previews');
    const template = document.getElementById('sop_batch_file_template');
    const status = document.getElementById('sop_batch_validation');
    const submit = document.getElementById('sop_batch_submit');
    const maxBytes = Number(input.dataset.maxBytes);
    let files = [];
    let valid = false;
    let submitting = false;

    function displayName(file) {
        const name = file.name.trim();
        const dot = name.lastIndexOf('.');
        return (dot < 0 ? name : name.slice(0, dot)).trim();
    }
    function synchronizeInput() {
        const transfer = new DataTransfer();
        files.forEach(file => transfer.items.add(file));
        input.files = transfer.files;
    }
    function render() {
        previews.replaceChildren();
        list.classList.toggle('hidden', files.length === 0);
        const names = files.map(file => displayName(file).toUpperCase());
        valid = files.length >= 1 && files.length <= 20;
        files.forEach((file, index) => {
            const name = displayName(file);
            const fileValid = file.size > 0 && file.size <= maxBytes && name.length > 0 && name.length <= 200
                && names.indexOf(names[index]) === names.lastIndexOf(names[index]);
            valid &&= fileValid;
            const fragment = template.content.cloneNode(true);
            fragment.querySelector('[data-dz-name]').textContent = file.name;
            fragment.querySelector('[data-dz-size]').textContent = Math.ceil(file.size / 1024) + ' KB';
            fragment.querySelector('[data-sop-file-validation]').textContent = fileValid ? input.dataset.valid : input.dataset.invalid;
            fragment.querySelector('[data-dz-remove]').addEventListener('click', function () {
                if (submitting) return;
                files.splice(index, 1);
                synchronizeInput();
                render();
            });
            previews.append(fragment);
        });
        status.textContent = files.length > 20 ? input.dataset.count : files.length > 0 && !valid ? input.dataset.invalid : '';
        submit.disabled = !valid || submitting;
    }
    function appendFiles(selected) {
        if (submitting || !selected || selected.length === 0) return;
        // Keep duplicates/over-limit entries visible; block instead of silently dropping files.
        files.push(...Array.from(selected));
        synchronizeInput();
        render();
    }
    function chooseFiles() {
        if (submitting) return;
        // Allow reselecting a removed filename; restore the queue on cancel/final POST.
        input.value = '';
        input.click();
    }
    browse.addEventListener('click', function (event) {
        event.stopPropagation();
        chooseFiles();
    });
    zone.addEventListener('click', function (event) {
        if (!event.target.closest('#sop_batch_browse')) chooseFiles();
    });
    zone.addEventListener('keydown', function (event) {
        if (event.target !== zone || (event.key !== 'Enter' && event.key !== ' ')) return;
        event.preventDefault();
        chooseFiles();
    });
    input.addEventListener('change', function () { appendFiles(input.files); });
    input.addEventListener('cancel', synchronizeInput);
    ['dragenter', 'dragover'].forEach(eventName => {
        zone.addEventListener(eventName, function (event) {
            event.preventDefault();
            event.stopPropagation();
            if (!submitting) zone.classList.add('dz-drag-hover');
        });
    });
    ['dragleave', 'drop'].forEach(eventName => {
        zone.addEventListener(eventName, function (event) {
            event.preventDefault();
            event.stopPropagation();
            zone.classList.remove('dz-drag-hover');
        });
    });
    zone.addEventListener('drop', function (event) { appendFiles(event.dataTransfer?.files); });
    form.addEventListener('submit', function (event) {
        if (!valid || submitting) {
            event.preventDefault();
            status.textContent = files.length > 20 ? input.dataset.count : input.dataset.invalid;
            zone.focus();
            return;
        }
        synchronizeInput();
        submitting = true;
        submit.disabled = true;
        browse.disabled = true;
        previews.querySelectorAll('[data-dz-remove]').forEach(button => button.disabled = true);
        // Normal multipart POST: no per-file endpoint, fetch(), processQueue() or allocation.
    });
    render();
})();
