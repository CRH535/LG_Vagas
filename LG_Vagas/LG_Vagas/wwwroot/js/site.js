// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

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
    form.addEventListener('submit', () => {
        form.querySelector('[data-upload-submit]').disabled = true;
        form.querySelector('[data-upload-status]').textContent = 'Enviando currículo…';
        form.setAttribute('aria-busy', 'true');
    });
});
