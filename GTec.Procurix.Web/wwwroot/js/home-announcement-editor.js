(() => {
    const selector = '#home_announcement_content_editor';
    const textarea = document.querySelector(selector);

    if (!textarea || textarea.readOnly || typeof window.tinymce === 'undefined') {
        return;
    }

    window.tinymce.init({
        selector,
        license_key: 'gpl',
        height: 420,
        min_height: 320,
        menubar: false,
        branding: false,
        promotion: false,
        statusbar: false,
        resize: true,
        convert_urls: false,
        browser_spellcheck: true,
        contextmenu: false,
        plugins: 'autolink lists link table code wordcount',
        toolbar: 'undo redo | blocks | bold italic underline | bullist numlist | alignleft aligncenter alignright | link table | removeformat | code',
        block_formats: '段落=p; 標題 2=h2; 標題 3=h3; 標題 4=h4; 引用=blockquote',
        valid_elements: 'p,br,strong/b,em/i,u,s,h2,h3,h4,blockquote,ul,ol,li,a[href|target|rel|title],table,thead,tbody,tfoot,tr,th[colspan|rowspan|scope],td[colspan|rowspan]',
        link_default_target: '_blank',
        link_assume_external_targets: 'https',
        content_style: `
            body {
                font-family: Inter, "Noto Sans TC", "Microsoft JhengHei", sans-serif;
                font-size: 15px;
                line-height: 1.8;
                color: #252f4a;
                padding: 16px;
                overflow-wrap: anywhere;
                word-break: break-word;
            }
            p { margin: 0 0 1em; }
            h2, h3, h4 { margin: 1.25em 0 .6em; font-weight: 600; line-height: 1.4; }
            ul, ol { padding-inline-start: 1.5rem; margin: 0 0 1em; }
            blockquote { margin: 1em 0; padding-inline-start: 1rem; border-inline-start: 3px solid #e4e6ef; }
            table { width: 100%; border-collapse: collapse; }
            th, td { border: 1px solid #e4e6ef; padding: 8px; vertical-align: top; }
        `,
        setup(editor) {
            editor.on('change input undo redo', () => editor.save());
        }
    });

    const form = textarea.closest('form');
    if (form) {
        form.addEventListener('submit', () => window.tinymce.triggerSave());
    }
})();
