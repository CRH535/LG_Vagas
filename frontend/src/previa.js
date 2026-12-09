import { chamarApi } from './api.js';

export async function carregarPrevia(pagina, base, aviso, renderizar, login, redirecionar = () => false) {
    const carregando = pagina.querySelector('[data-previa-carregando]');
    try {
        const resposta = await chamarApi(base, pagina.dataset.previaApi);
        if (renderizar(await resposta.json()) === false) return false;
        pagina.querySelector('[data-previa-conteudo]').hidden = false;
        return true;
    } catch (erro) {
        if (erro.status === 401) {
            location.assign(base + login + '?' + new URLSearchParams({ returnUrl: location.pathname + location.search }));
        } else if (!redirecionar(erro)) {
            aviso.replaceChildren(document.createTextNode((erro.message || 'Não foi possível carregar esta tela. Verifique sua conexão e tente novamente.') + ' '));
            const tentar = document.createElement('button');
            tentar.type = 'button';
            tentar.className = 'btn btn-outline-primary btn-sm ms-2';
            tentar.textContent = 'Tentar novamente';
            tentar.addEventListener('click', () => {
                aviso.hidden = true;
                carregando.hidden = false;
                carregarPrevia(pagina, base, aviso, renderizar, login, redirecionar);
            }, { once: true });
            aviso.append(tentar);
            aviso.classList.add('alert-danger');
            aviso.hidden = false;
            aviso.focus();
        }
        return false;
    } finally {
        carregando.hidden = true;
    }
}

export function elemento(tag, classe, texto) {
    const no = document.createElement(tag);
    if (classe) no.className = classe;
    if (texto !== undefined) no.textContent = texto ?? '';
    return no;
}

export function link(href, classe, texto) {
    const no = elemento('a', classe, texto);
    no.href = href;
    return no;
}

export function formularioPost(action, rotulo, { classe = 'btn-primary btn-sm', confirmacao, desabilitado = false } = {}) {
    const form = elemento('form');
    form.method = 'post';
    form.action = action;
    const botao = elemento('button', 'btn ' + classe, rotulo);
    botao.type = 'submit';
    botao.disabled = desabilitado;
    form.append(botao);
    if (confirmacao) form.addEventListener('submit', evento => { if (!window.confirm(confirmacao)) evento.preventDefault(); });
    return form;
}

export function preencherLista(container, itens, renderizar, vazio, classe = 'lv-list-stack') {
    container.className = itens.length ? classe : 'lv-empty lv-empty-compact';
    container.replaceChildren(...(itens.length ? itens.map(renderizar) : [vazio]));
}

export function dataLocal(valor, comHorario = false) {
    const data = new Date(valor);
    const dia = data.toLocaleDateString('pt-BR');
    return comHorario ? dia + ' ' + data.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : dia;
}
