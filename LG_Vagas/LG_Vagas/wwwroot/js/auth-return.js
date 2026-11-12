(() => {
    const parameters = new URLSearchParams(window.location.hash.slice(1));
    const error = parameters.get('error_code') || parameters.get('error');
    const returned = parameters.has('access_token') || parameters.has('type');
    if (!error && !returned) return;

    // The server validates identity during password login; URL fragments grant no session.
    let message = document.getElementById('auth-return-message');
    if (!message) {
        message = document.createElement('p');
        message.className = 'alert alert-info';
        message.setAttribute('role', 'status');
        document.getElementById('conteudo-principal').prepend(message);
    }
    message.textContent = error === 'otp_expired'
        ? 'Este link expirou ou já foi utilizado. Se você já confirmou o cadastro, entre com seu e-mail e senha.'
        : error
            ? 'Não foi possível validar este link. Tente entrar com seu e-mail e senha para verificar o cadastro.'
            : 'Retorno da confirmação recebido. Entre com seu e-mail e senha para acessar sua conta.';
    message.hidden = false;
    window.history.replaceState(null, '', window.location.pathname + window.location.search);
})();
