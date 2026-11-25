import { dataLocal, formularioPost } from './previa.js';

const normalizar = valor => valor.trim().normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

function preencherCartao(modelo, item, base) {
    const cartao = modelo.content.firstElementChild.cloneNode(true);
    const buscar = seletor => cartao.querySelector(seletor);
    const texto = (seletor, valor) => { buscar(seletor).textContent = valor; };
    const vaga = item.vaga;
    const apresentacao = item.apresentacao;
    cartao.dataset.candidaturaGrupo = apresentacao.grupo;
    texto('.candidatura-marca', vaga.empresa.trim().charAt(0).toUpperCase() || 'V');
    texto('[data-candidatura-titulo]', vaga.titulo);
    texto('[data-candidatura-empresa]', vaga.empresa);
    texto('[data-candidatura-descricao]', [vaga.cidade, vaga.modalidade, vaga.tipoContrato].filter(Boolean).join(' · '));
    texto('[data-candidatura-status]', apresentacao.rotulo);
    texto('[data-candidatura-nota]', apresentacao.nota);
    texto('[data-candidatura-mensagem]', item.mensagem?.trim() || 'Você não enviou uma mensagem.');
    texto('[data-candidatura-acao]', ['aprovadas', 'recusadas'].includes(apresentacao.grupo) ? 'Ver resultado' : 'Ver candidatura');
    const enviada = buscar('[data-candidatura-enviada]');
    enviada.dateTime = item.criadaEmUtc;
    enviada.textContent = dataLocal(item.criadaEmUtc);
    const atualizacao = buscar('[data-candidatura-atualizacao]');
    atualizacao.hidden = !item.atualizadaEmUtc;
    if (item.atualizadaEmUtc) {
        const data = atualizacao.querySelector('time');
        data.dateTime = item.atualizadaEmUtc;
        data.textContent = dataLocal(item.atualizadaEmUtc);
    }
    const link = buscar('[data-candidatura-ver-vaga]');
    link.href = base + 'novo/vagas/' + encodeURIComponent(vaga.id);
    link.hidden = !item.podeVerVaga;
    if (item.podeCancelar) buscar('.candidatura-acoes').append(formularioPost(
        base + 'Portal/CancelarCandidatura/' + encodeURIComponent(item.id), 'Cancelar candidatura',
        { classe: 'btn-outline-danger btn-sm' }));
    return cartao;
}

function iniciarCandidaturas(painel) {
    const controles = painel.querySelector('[data-candidaturas-controles]');
    const busca = controles.querySelector('input');
    const botoes = [...controles.querySelectorAll('[data-candidatura-filtro]')];
    const semResultados = painel.querySelector('[data-candidaturas-sem-resultados]');
    const resultado = painel.querySelector('[data-candidaturas-resultados]');
    const itens = [...painel.querySelectorAll('[data-candidaturas-lista] > article')].map(cartao => ({
        cartao,
        grupo: cartao.dataset.candidaturaGrupo,
        busca: normalizar(cartao.querySelector('[data-candidatura-titulo]').textContent + ' ' +
            cartao.querySelector('[data-candidatura-empresa]').textContent)
    }));
    painel.querySelector('[data-candidaturas-vazio]').hidden = itens.length > 0;
    const contagens = new Map([['todas', itens.length]]);
    for (const item of itens) contagens.set(item.grupo, (contagens.get(item.grupo) ?? 0) + 1);
    for (const contador of painel.querySelectorAll('[data-candidaturas-contagem]')) {
        const total = contagens.get(contador.dataset.candidaturasContagem) ?? 0;
        contador.textContent = contador.closest('button') ? `(${total})` : total;
    }
    controles.querySelector('[data-candidatura-filtro="canceladas"]').hidden = !contagens.has('canceladas');
    if (!itens.length) return;

    let filtro = 'todas';
    function atualizar() {
        const termo = normalizar(busca.value);
        let visiveis = 0;
        for (const { cartao, grupo, busca: texto } of itens) {
            const exibir = (filtro === 'todas' || grupo === filtro) && texto.includes(termo);
            cartao.hidden = !exibir;
            if (exibir) visiveis++;
        }
        for (const botao of botoes) botao.setAttribute('aria-pressed', String(botao.dataset.candidaturaFiltro === filtro));
        semResultados.hidden = visiveis > 0;
        resultado.textContent = visiveis === 1 ? '1 candidatura encontrada' : `${visiveis} candidaturas encontradas`;
    }
    busca.addEventListener('input', atualizar);
    for (const botao of botoes) {
        botao.addEventListener('click', () => {
            filtro = botao.dataset.candidaturaFiltro;
            atualizar();
        });
    }
    painel.querySelector('[data-candidaturas-limpar]').addEventListener('click', () => {
        filtro = 'todas';
        busca.value = '';
        atualizar();
        busca.focus();
    });
    controles.hidden = false;
}

export function renderizarCandidaturas(pagina, base, itens) {
    const painel = pagina.querySelector('[data-candidaturas]');
    const modelo = painel.querySelector('[data-candidaturas-modelo]');
    painel.querySelector('[data-candidaturas-lista]').replaceChildren(...itens.map(item => preencherCartao(modelo, item, base)));
    iniciarCandidaturas(painel);
}

const painelLegado = document.querySelector('[data-candidaturas]');
if (painelLegado && painelLegado.dataset.candidaturasPrevia !== 'true') iniciarCandidaturas(painelLegado);
