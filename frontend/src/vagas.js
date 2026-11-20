import pagina from './vagas.html?raw';
import { cartaoVaga } from './cartoes.js';

const raiz = document.querySelector('#lista-vagas');
raiz.innerHTML = pagina;

const { api, detalhe, preview, publicar, legado } = raiz.dataset;
const filtros = new URLSearchParams(window.location.search);
const busca = filtros.get('busca') ?? '';
const modalidade = filtros.get('modalidade') ?? '';

raiz.querySelector('form').action = preview;
raiz.querySelector('#busca').value = busca;
const seletorModalidade = raiz.querySelector('#modalidade');
seletorModalidade.value = modalidade;
if (seletorModalidade.selectedIndex === -1) seletorModalidade.selectedIndex = 0;
raiz.querySelector('#publicar-vaga').href = publicar;
raiz.querySelector('#vagas-vazias a').href = preview;
raiz.querySelector('#erro-vagas a').href = legado;

const total = raiz.querySelector('#total-vagas');
const resultados = raiz.querySelector('#resultados-vagas');

async function carregarVagas() {
    try {
        const query = new URLSearchParams({ busca, modalidade });
        const resposta = await fetch(`${api}?${query}`, { headers: { Accept: 'application/json' } });
        if (!resposta.ok) throw new Error(`HTTP ${resposta.status}`);
        const { itens } = await resposta.json();
        resultados.replaceChildren(...itens.map(vaga => cartaoVaga(vaga, detalhe)));
        total.textContent = `${itens.length} resultado(s)`;
        raiz.querySelector('#vagas-vazias').hidden = itens.length !== 0;
    } catch {
        total.textContent = 'Vagas indisponíveis';
        raiz.querySelector('#erro-vagas').hidden = false;
    }
}

carregarVagas();
