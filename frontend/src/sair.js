import { chamarApi } from './api.js';

const form = document.querySelector('[data-sair-api]');
const aviso = document.querySelector('[data-sair-erro]');
const botao = form.querySelector('[type="submit"]');
const base = form.dataset.sairApi;

form.addEventListener('submit', async evento => {
    if (evento.defaultPrevented) return;
    evento.preventDefault();
    if (botao.disabled) return;
    aviso.hidden = true;
    botao.disabled = true;
    form.setAttribute('aria-busy', 'true');
    try {
        await chamarApi(base, 'auth/sessao', 'DELETE');
        location.assign(base);
    } catch (erro) {
        if (erro.status === 401) location.assign(base);
        else {
            aviso.textContent = erro.message || 'Não foi possível sair da conta. Verifique sua conexão e tente novamente.';
            aviso.hidden = false;
            aviso.focus();
        }
    } finally {
        botao.disabled = false;
        form.removeAttribute('aria-busy');
    }
});
