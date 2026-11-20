// Alternância do tema sem alterar configurações de outros usuários.
(function () {
    const button = document.getElementById('theme-toggle');
    if (!button) return;
    const updateText = () => {
        const dark = document.documentElement.getAttribute('data-bs-theme') !== 'light';
        button.textContent = dark ? 'Tema claro' : 'Tema escuro';
        button.setAttribute('aria-pressed', String(!dark));
    };
    updateText();
    button.addEventListener('click', () => {
        const theme = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        document.documentElement.setAttribute('data-bs-theme', theme);
        try { localStorage.setItem('lgvagas-theme', theme); } catch (_) { /* Persistência opcional */ }
        updateText();
    });
})();

document.querySelectorAll('[data-upload-form]').forEach(form => {
    if (form.closest('[data-conta-previa]')) return;
    form.addEventListener('submit', () => {
        form.querySelector('[data-upload-submit]').disabled = true;
        form.querySelector('[data-upload-status]').textContent = 'Enviando currículo…';
        form.setAttribute('aria-busy', 'true');
    });
});

document.addEventListener('submit', event => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.matches('form[method="post"]:not([data-upload-form])') ||
        event.defaultPrevented || !form.checkValidity()) return;
    // Let validation/confirmation handlers finish before changing the controls.
    queueMicrotask(() => {
        if (event.defaultPrevented) return;
        form.setAttribute('aria-busy', 'true');
        const button = event.submitter;
        if (button && !button.name) {
            button.disabled = true;
            button.textContent = 'Aguarde…';
        }
    });
});
window.addEventListener('pageshow', event => {
    if (event.persisted) location.reload();
});
