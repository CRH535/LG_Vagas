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

const mainNav = document.querySelector('.lv-navbar');
if (mainNav) {
    const toggle = mainNav.querySelector('.navbar-toggler');
    const menu = document.getElementById(toggle.getAttribute('aria-controls'));
    const currentPath = location.pathname.replace(/\/$/, '').toLowerCase();
    const currentLink = [...mainNav.querySelectorAll('.navbar-nav a, .lv-navbar-actions a')]
        .find(link => link.pathname.replace(/\/$/, '').toLowerCase() === currentPath);
    currentLink?.setAttribute('aria-current', 'page');

    const desktop = window.matchMedia('(min-width: 1200px)');
    const isExpanded = () => toggle.getAttribute('aria-expanded') === 'true';
    let closeAfterOpening = false;
    const isOpen = () => !desktop.matches && isExpanded();
    const closeMenu = () => {
        if (menu.classList.contains('collapsing')) {
            closeAfterOpening = true;
            return;
        }
        if (!desktop.matches && menu.contains(document.activeElement)) toggle.focus({ preventScroll: true });
        bootstrap.Collapse.getOrCreateInstance(menu, { toggle: false }).hide();
    };
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || !mainNav.contains(event.target) || !isOpen()) return;
        event.preventDefault();
        closeMenu();
    });
    document.addEventListener('click', event => {
        if (isOpen() && !mainNav.contains(event.target)) closeMenu();
    });
    menu.addEventListener('shown.bs.collapse', () => {
        if (closeAfterOpening || desktop.matches) {
            closeAfterOpening = false;
            closeMenu();
        }
    });
    desktop.addEventListener('change', event => {
        if (event.matches && isExpanded()) closeMenu();
    });
}
