(() => {
    const button = document.querySelector('.login-password-toggle');
    const password = document.getElementById(button.getAttribute('aria-controls'));

    button.hidden = false;
    button.addEventListener('click', () => {
        const reveal = password.type === 'password';
        password.type = reveal ? 'text' : 'password';
        button.setAttribute('aria-label', reveal ? 'Ocultar senha' : 'Mostrar senha');
    });
})();
