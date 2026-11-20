import html from './portal.html?raw';
import { chamarApi } from './api.js';
import { mostrarAvisoGestao } from './gestao-aviso.js';
import { cartaoServico, cartaoVaga, preencherEtiquetas, precoServico } from './cartoes.js';

const raiz = document.querySelector('#portal-preview');
const { tela, api, base } = raiz.dataset;
const filtros = new URLSearchParams(location.search);
const modelos = document.createElement('template');
modelos.innerHTML = html;
const pagina = modelos.content.querySelector(`[data-tela="${tela}"]`).content.cloneNode(true);

const buscar = seletor => pagina.querySelector(seletor);
const texto = (seletor, valor) => { buscar(seletor).textContent = valor ?? ''; };
const url = caminho => base + caminho;
const login = () => 'novo/entrar?' + new URLSearchParams({ returnUrl: location.pathname });

function elemento(tag, conteudo, classes) {
    const item = document.createElement(tag);
    item.textContent = conteudo;
    if (classes) item.className = classes;
    return item;
}

function botao(titulo, caminho, classes = 'btn btn-primary w-100') {
    const item = elemento('a', titulo, classes);
    item.href = url(caminho);
    return item;
}

function renderizarResumo(dados) {
    texto('[data-saudacao]', `Bem-vindo, ${dados.nome}!`);
    texto('[data-nome]', dados.nome);
    texto('[data-avatar]', dados.nome.trim().charAt(0).toUpperCase() || 'V');
    texto('[data-conta]', dados.autenticado ? 'Conta conectada' : 'Visitante');
    texto('[data-total-vagas]', dados.totalVagas);
    texto('[data-total-servicos]', dados.totalServicos);
    texto('[data-total-candidaturas]', dados.minhasCandidaturas);
    buscar('[data-vagas]').append(...dados.vagas.map(vaga => cartaoVaga(vaga, url('novo/vagas/'))));
    buscar('[data-servicos]').append(...dados.servicos.map(servico => cartaoServico(servico, url('novo/servicos/'))));
}

function renderizarServicos({ itens }) {
    buscar('form').action = url('novo/servicos');
    buscar('#busca').value = filtros.get('busca') ?? '';
    const categoria = buscar('#categoria');
    categoria.value = filtros.get('categoria') ?? '';
    if (categoria.selectedIndex === -1) categoria.selectedIndex = 0;
    texto('[data-total-servicos]', `${itens.length} serviço(s)`);
    if (itens.length) buscar('[data-vazio]').remove();
    buscar('[data-servicos]').append(...itens.map(servico => cartaoServico(servico, url('novo/servicos/'))));
}

function renderizarVaga(dados) {
    const vaga = dados.vaga;
    texto('h1', vaga.titulo);
    texto('[data-local]', `${vaga.empresa} · ${vaga.cidade ?? ''}`);
    texto('[data-descricao]', dados.descricao);
    if (!vaga.demonstracao) buscar('.lv-demo-tag').remove();
    preencherEtiquetas(buscar('.lv-tags'), [vaga.modalidade, vaga.tipoContrato, vaga.faixaSalarial]);
    if (dados.requisitos?.trim()) texto('[data-requisitos] p', dados.requisitos);
    else buscar('[data-requisitos]').remove();

    const acoes = buscar('[data-acoes]');
    if (!dados.ativa) {
        acoes.append(elemento('div', 'Vaga encerrada, não recebe candidaturas.', 'alert alert-warning'));
    } else if (vaga.demonstracao) {
        const indisponivel = elemento('button', 'Candidatura indisponível', 'btn btn-primary w-100');
        indisponivel.disabled = true;
        acoes.append(elemento('p', 'Este anúncio é apenas uma demonstração. Não é possível se candidatar.'), indisponivel);
    } else if (!dados.autenticado) {
        acoes.append(elemento('p', 'Entre na sua conta para se candidatar a esta vaga.'),
            botao('Entrar e candidatar-se', login()));
    } else if (dados.jaCandidatou) {
        acoes.append(elemento('div', 'Você já se candidatou a esta vaga.', 'alert alert-success mb-2'),
            botao('Ver minhas candidaturas', 'novo/gestao/Candidaturas', 'btn btn-outline-primary w-100'));
    } else if (dados.titular) {
        acoes.append(botao('Gerenciar candidaturas', 'novo/gestao/GerenciarVaga/' + encodeURIComponent(vaga.id), 'btn btn-outline-primary w-100'));
    } else {
        acoes.append(elemento('p', 'Envie uma apresentação para registrar seu interesse nesta oportunidade.'),
            botao('Candidatar-se à vaga', 'novo/gestao/Candidatar/' + encodeURIComponent(vaga.id)));
    }

    if (dados.autenticado) montarFavorito(acoes, vaga.id, dados.salva);
}

function montarFavorito(acoes, id, salvo) {
    const rotulo = () => salvo ? 'Remover dos salvos' : '♡ Salvar vaga';
    const botao = elemento('button', rotulo(), 'btn btn-outline-secondary w-100 mt-2');
    botao.type = 'button';
    botao.setAttribute('aria-pressed', String(salvo));
    const aviso = elemento('p', '', 'mt-2 mb-0');
    aviso.setAttribute('role', 'status');
    botao.addEventListener('click', async () => {
        botao.disabled = true;
        aviso.textContent = '';
        try {
            await chamarApi(base, 'me/favoritos/' + encodeURIComponent(id), salvo ? 'DELETE' : 'PUT');
            salvo = !salvo;
            botao.textContent = rotulo();
            botao.setAttribute('aria-pressed', String(salvo));
            aviso.textContent = salvo ? 'Vaga salva.' : 'Vaga removida dos salvos.';
        } catch (erro) {
            if (erro.status === 401) location.assign(url(login()));
            else aviso.textContent = erro.status ? erro.message : 'Não foi possível atualizar a vaga. Tente novamente.';
        } finally { botao.disabled = false; }
    });
    acoes.append(botao, aviso);
}

function renderizarServico(dados) {
    const servico = dados.servico;
    texto('h1', servico.titulo);
    texto('[data-local]', `${servico.categoria} · ${servico.cidade ?? ''}`);
    texto('[data-descricao]', dados.descricao);
    texto('[data-avatar]', servico.profissional.charAt(0).toUpperCase() || 'P');
    texto('[data-nome]', servico.profissional);
    texto('[data-cidade]', servico.cidade);
    if (!servico.demonstracao) buscar('.lv-demo-tag').remove();
    preencherEtiquetas(buscar('.lv-tags'), [precoServico(servico)]);

    const classes = 'btn btn-primary w-100 mb-2';
    const acoes = buscar('[data-acoes]');
    if (!dados.ativo) acoes.append(elemento('div', 'Serviço temporariamente indisponível.', 'alert alert-warning'));
    else if (servico.demonstracao) acoes.append(elemento('p', 'Este serviço é fictício e não recebe solicitações.', 'lv-fineprint'));
    else if (dados.titular) acoes.append(botao('Gerenciar meu serviço', 'novo/gestao/MeusAnuncios', classes));
    else if (dados.autenticado) acoes.append(botao('Solicitar serviço', 'novo/gestao/SolicitarServico/' + encodeURIComponent(servico.id), classes));
    else acoes.append(botao('Entrar para solicitar', login(), classes));
}

function renderizarPortfolio(dados) {
    texto('h1', dados.nome);
    document.title = `${dados.nome} · Portfólio - LG Vagas`;
    texto('[data-titulo-profissional]', dados.tituloProfissional);
    texto('[data-local]', dados.cidade?.trim() ? `${dados.area ?? ''} · ${dados.cidade}` : dados.area);
    if (!dados.titular) buscar('[data-editar]').remove();
    if (dados.publico) buscar('[data-privado]').remove();
    if (dados.apresentacao?.trim()) buscar('[data-apresentacao]').classList.add('lv-preline');
    texto('[data-apresentacao]', dados.apresentacao?.trim() ? dados.apresentacao : 'Apresentação ainda não informada.');
    for (const [seletor, endereco] of [['[data-linkedin]', dados.linkedInUrl], ['[data-site]', dados.siteProfissional]]) {
        if (endereco) buscar(seletor).href = endereco;
        else buscar(seletor).remove();
    }
    for (const secao of pagina.querySelectorAll('[data-secao]')) {
        const valor = dados[secao.dataset.secao];
        secao.textContent = valor?.trim() ? valor : 'Ainda não informado.';
    }
}

const renderizar = {
    resumo: renderizarResumo,
    vaga: renderizarVaga,
    servicos: renderizarServicos,
    servico: renderizarServico,
    portfolio: renderizarPortfolio,
};

async function carregarPagina() {
    const consulta = tela === 'servicos' ? '?' + new URLSearchParams({
        busca: filtros.get('busca') ?? '',
        categoria: filtros.get('categoria') ?? '',
    }) : '';
    const aviso = document.querySelector('#portal-aviso');
    try {
        const resposta = await fetch(api + consulta, { headers: { Accept: 'application/json' } });
        if (resposta.status === 404) {
            aviso.textContent = 'Página não encontrada.';
            return;
        }
        if (!resposta.ok) throw new Error(`HTTP ${resposta.status}`);
        renderizar[tela](await resposta.json());
        for (const link of pagina.querySelectorAll('[data-link]')) link.href = url(link.dataset.link);
        raiz.replaceChildren(pagina);
        mostrarAvisoGestao(document.querySelector('[data-gestao-aviso]'));
    } catch {
        aviso.textContent = 'Não foi possível carregar esta tela.';
    }
}

carregarPagina();
