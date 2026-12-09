import { preencherEtiquetas } from './cartoes.js';

const raiz = document.querySelector('#lista-vagas');
const { api, detalhe } = raiz.dataset;
const resultados = raiz.querySelector('#resultados-vagas');
const relativo = new Intl.RelativeTimeFormat('pt-BR', { style: 'long', numeric: 'auto' });
const calendario = new Intl.DateTimeFormat('pt-BR');

function exibirData(elemento, valor) {
    const data = new Date(valor);
    if (!Number.isFinite(data.getTime())) {
        elemento.hidden = true;
        return;
    }
    const horas = Math.max(0, Math.floor((Date.now() - data.getTime()) / 3600000));
    elemento.dateTime = data.toISOString();
    elemento.title = calendario.format(data);
    if (horas >= 24) {
        elemento.textContent = relativo.format(-Math.floor(horas / 24), 'day');
    } else {
        elemento.textContent = horas === 0 ? 'Agora há pouco' : relativo.format(-horas, 'hour');
    }
}

function montarVaga(vaga) {
    const item = raiz.querySelector('#modelo-vaga').content.cloneNode(true);
    const buscar = seletor => item.querySelector(seletor);
    const url = detalhe + encodeURIComponent(vaga.id);
    const titulo = buscar('[data-vaga-titulo]');
    titulo.textContent = vaga.titulo;
    titulo.href = url;
    buscar('.vagas-item-detalhe').href = url;
    buscar('.vagas-item-marca').textContent = vaga.empresa.trim().charAt(0).toUpperCase() || 'V';
    buscar('[data-vaga-empresa]').textContent = vaga.empresa;
    buscar('.lv-demo-tag').hidden = !vaga.demonstracao;
    const local = buscar('.vagas-item-local');
    local.textContent = [vaga.modalidade, vaga.cidade].filter(Boolean).join(' · ');
    local.hidden = !local.textContent;
    const salario = buscar('.vagas-item-salario');
    salario.textContent = vaga.faixaSalarial ?? '';
    salario.hidden = !salario.textContent.trim();
    const etiquetas = buscar('.vagas-item-etiquetas');
    etiquetas.replaceChildren();
    preencherEtiquetas(etiquetas, [vaga.tipoContrato, vaga.modalidade]);
    exibirData(buscar('time'), vaga.criadaEmUtc);
    return item;
}

function atualizarOpcoes(id, opcoes) {
    const seletor = raiz.querySelector('#' + id);
    const atual = seletor.value;
    seletor.length = 1;
    for (const valor of new Set(atual ? [...opcoes, atual] : opcoes)) {
        seletor.add(new Option(valor, valor));
    }
    seletor.value = atual;
}

async function carregarVagas() {
    const total = raiz.querySelector('#total-vagas');
    try {
        const query = new URLSearchParams(new FormData(raiz.querySelector('.vagas-form')));
        raiz.querySelector('#erro-vagas').hidden = true;
        const resposta = await fetch(`${api}?${query}`, { headers: { Accept: 'application/json' } });
        if (!resposta.ok) throw Object.assign(new Error('Falha ao consultar vagas.'), { status: resposta.status });
        const { itens, areas, contratos, experiencias } = await resposta.json();
        atualizarOpcoes('area', areas);
        atualizarOpcoes('contrato', contratos);
        atualizarOpcoes('experiencia', experiencias);
        resultados.replaceChildren(...itens.map(montarVaga));
        total.textContent = itens.length === 1 ? '1 vaga encontrada' : `${itens.length} vagas encontradas`;
        raiz.querySelector('#vagas-vazias').hidden = itens.length !== 0;
    } catch (erro) {
        total.textContent = 'Não foi possível carregar as vagas.';
        const aviso = raiz.querySelector('#erro-vagas');
        aviso.replaceChildren(document.createTextNode(
            erro.status ? `O servidor respondeu com erro (${erro.status}). ` : 'Verifique sua conexão com a internet. '));
        const tentar = document.createElement('button');
        tentar.type = 'button';
        tentar.className = 'btn btn-outline-primary btn-sm ms-2';
        tentar.textContent = 'Tentar novamente';
        tentar.addEventListener('click', carregarVagas, { once: true });
        aviso.append(tentar);
        aviso.hidden = false;
    }
}

if (api) {
    carregarVagas();
} else {
    for (const data of resultados.querySelectorAll('time')) exibirData(data, data.dateTime);
}
