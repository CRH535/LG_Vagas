const chave = 'lgvagas-gestao-aviso';

export function guardarAvisoGestao(mensagem) {
    try { sessionStorage.setItem(chave, mensagem); }
    catch { /* A operação pode continuar com armazenamento do navegador indisponível. */ }
}

export function mostrarAvisoGestao(aviso) {
    let mensagem;
    try {
        mensagem = sessionStorage.getItem(chave);
        if (mensagem) sessionStorage.removeItem(chave);
    } catch { return; }
    if (!mensagem) return;
    aviso.textContent = mensagem;
    aviso.classList.add('alert-success');
    aviso.hidden = false;
}
