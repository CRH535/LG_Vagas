import { chamarApi } from './api.js';
import { cartaoServico, cartaoVaga } from './cartoes.js';

const painel = document.querySelector('[data-painel]');
const buscar = seletor => painel.querySelector(seletor);
const feed = buscar('[data-feed]');
const vazio = buscar('[data-feed-vazio]');
const filtros = buscar('.painel-filtros');
const catalogo = buscar('[data-ver-catalogo]');

function selecionar(filtro) {
    for (const botao of filtros.querySelectorAll('button')) {
        botao.setAttribute('aria-pressed', String(botao.dataset.filtro === filtro));
    }
    let visiveis = 0;
    for (const item of feed.querySelectorAll('[data-tipo]')) {
        item.hidden = filtro !== 'todos' && filtro !== item.dataset.tipo;
        if (!item.hidden) visiveis++;
    }
    vazio.hidden = visiveis > 0;
    vazio.textContent = 'Ainda não há oportunidades nesta seleção.';
    const servicos = filtro === 'servicos';
    catalogo.href = servicos ? catalogo.dataset.servicosUrl : catalogo.dataset.vagasUrl;
    catalogo.textContent = servicos ? 'Ver todos os serviços' : 'Ver todas as vagas';
}

function montarFeed({ vagas, servicos }) {
    const itens = document.createDocumentFragment();
    const adicionar = (tipo, cartao) => {
        const item = document.createElement('div');
        item.dataset.tipo = tipo;
        item.append(cartao);
        itens.append(item);
    };
    for (let i = 0; i < Math.max(vagas.length, servicos.length); i++) {
        if (vagas[i]) adicionar('vagas', cartaoVaga(vagas[i], painel.dataset.vagaUrl));
        if (servicos[i]) adicionar('servicos', cartaoServico(servicos[i], painel.dataset.servicoUrl));
    }
    feed.replaceChildren(itens, vazio);
    feed.hidden = false;
}

function montarProfissional(perfil) {
    const item = document.createElement('li');
    const avatar = document.createElement('span');
    avatar.className = 'painel-avatar';
    avatar.setAttribute('aria-hidden', 'true');
    avatar.textContent = perfil.nome.trim().charAt(0).toUpperCase() || 'P';
    const descricao = document.createElement('div');
    const nome = document.createElement('strong');
    nome.textContent = perfil.nome;
    const titulo = document.createElement('span');
    titulo.textContent = perfil.titulo || perfil.cidade || '';
    descricao.append(nome, titulo);
    const link = document.createElement('a');
    link.className = 'btn btn-outline-primary btn-sm';
    link.href = painel.dataset.perfilUrl + encodeURIComponent(perfil.id);
    link.textContent = 'Ver perfil';
    link.setAttribute('aria-label', 'Ver perfil de ' + perfil.nome);
    item.append(avatar, descricao, link);
    return item;
}

async function iniciar() {
    const base = painel.dataset.carregar;
    const estado = buscar('[data-painel-estado]');
    const estadoProfissionais = buscar('[data-profissionais-estado]');

    const mostrarErro = mensagem => {
        estado.replaceChildren(document.createTextNode(mensagem + ' '));
        const tentar = document.createElement('button');
        tentar.type = 'button';
        tentar.className = 'btn btn-outline-primary btn-sm painel-tentar-novamente';
        tentar.textContent = 'Tentar novamente';
        tentar.addEventListener('click', iniciar);
        estado.append(tentar);
        estado.hidden = false;
        estadoProfissionais.textContent = 'Os perfis não puderam ser carregados.';
    };

    if (base) {
        estado.textContent = 'Carregando oportunidades…';
        estado.hidden = false;
        estadoProfissionais.textContent = 'Carregando perfis…';
        try {
            const resposta = await chamarApi(base, 'portal/resumo');
            const dados = await resposta.json();
            buscar('[data-nome]').textContent = dados.nome;
            for (const avatar of painel.querySelectorAll('[data-avatar]')) {
                avatar.textContent = dados.nome.trim().charAt(0).toUpperCase() || 'V';
            }
            buscar('[data-total-vagas]').textContent = dados.totalVagas;
            buscar('[data-total-servicos]').textContent = dados.totalServicos;
            buscar('[data-total-perfis]').textContent = dados.totalProfissionais;
            const candidaturas = buscar('[data-total-candidaturas]');
            if (candidaturas) candidaturas.textContent = dados.minhasCandidaturas;
            buscar('[data-profissionais]').replaceChildren(...dados.profissionais.map(montarProfissional));
            estadoProfissionais.textContent = 'Ainda não há perfis públicos em destaque.';
            estadoProfissionais.hidden = dados.profissionais.length > 0;
            montarFeed(dados);
            estado.hidden = true;
        } catch (erro) {
            mostrarErro(erro.message || 'Não foi possível carregar o painel. Verifique sua conexão e tente novamente.');
            return;
        }
    }
    filtros.hidden = false;
    if (!filtros.dataset.eventoRegistrado) {
        filtros.dataset.eventoRegistrado = 'true';
        filtros.addEventListener('click', event => {
            const botao = event.target.closest('button[data-filtro]');
            if (botao) selecionar(botao.dataset.filtro);
        });
    }
    selecionar('todos');
}

iniciar();
