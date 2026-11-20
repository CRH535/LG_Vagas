import { renderizarAdmin } from './admin-leitura.js';
import { carregarPrevia } from './previa.js';
import { chamarApi } from './api.js';
import { guardarAvisoGestao, mostrarAvisoGestao } from './gestao-aviso.js';

const pagina = document.querySelector('[data-admin-base]');
const base = pagina.dataset.adminBase;
const aviso = pagina.querySelector('[data-admin-aviso]');

function rotaAdmin(endereco) {
    const url = new URL(endereco);
    if (url.origin !== location.origin || !url.pathname.startsWith(base)) return null;
    return /^admin(?:\/(\w+)(?:\/([a-f\d-]+))?)?$/i.exec(url.pathname.slice(base.length));
}

const paginas = { index: '', usuarios: '/Usuarios', moderacao: '/Moderacao' };
const operacoes = {
    avaliar: ['PATCH', id => 'permissoes/' + id, campos => campos,
        campos => `Solicitação ${campos.decisao.toLowerCase()} e registrada no banco.`],
    moderacaovaga: ['PATCH', id => 'vagas/' + id, estadoModeracao, () => 'Estado da vaga registrado.'],
    moderacaoservico: ['PATCH', id => 'servicos/' + id, estadoModeracao, () => 'Estado do serviço registrado.'],
    excluirvaga: ['DELETE', id => 'vagas/' + id, semCorpo, () => 'Vaga retirada de circulação. O histórico foi preservado.'],
    excluirservico: ['DELETE', id => 'servicos/' + id, semCorpo, () => 'Serviço retirado de circulação. O histórico foi preservado.'],
    excluirexemplos: ['DELETE', () => 'exemplos', semCorpo, (_, resultado) =>
        `Exemplos excluídos definitivamente: ${resultado.vagas} vaga(s) e ${resultado.servicos} serviço(s). Anúncios reais foram preservados.`],
    desativarusuario: ['PATCH', estadoConta, campos => ({ ativa: false, confirmacao: campos.confirmacao }),
        () => 'Conta desativada e anúncios retirados de circulação. Os dados e permissões foram preservados.'],
    reativarusuario: ['PATCH', estadoConta, campos => ({ ativa: true, confirmacao: campos.confirmacao }),
        () => 'Conta reativada. Dados e permissões preservados; anúncios retirados de circulação continuam assim.'],
};

function estadoModeracao(_, form) { return { status: form.dataset.adminStatus }; }
function estadoConta(id) { return 'usuarios/' + id + '/estado'; }
function semCorpo() { return undefined; }

async function iniciar() {
    const pronta = await carregarPrevia(pagina, base, aviso,
        dados => renderizarAdmin(pagina, base, dados), 'novo/admin/acesso');
    if (!pronta) return;

    for (const link of pagina.querySelectorAll('a[href]:not([data-admin-legado])')) {
        const destino = new URL(link.href);
        const rota = rotaAdmin(link.href);
        if (rota) {
            const sufixo = paginas[(rota[1] ?? 'Index').toLowerCase()];
            if (sufixo !== undefined) link.href = base + 'novo/admin' + sufixo + destino.search + destino.hash;
        } else if (destino.origin === location.origin && destino.pathname === base + 'Account/TrocarSenha') {
            link.href = base + 'novo/conta/senha';
        }
    }
    for (const form of pagina.querySelectorAll('form[method="get"]')) {
        if (rotaAdmin(form.action)?.[1]?.toLowerCase() === 'usuarios') form.action = base + 'novo/admin/Usuarios';
    }

    mostrarAvisoGestao(aviso);

    for (const form of pagina.querySelectorAll('form[method="post"]')) {
        if (form.id === 'delete-account-form') continue;
        const rota = rotaAdmin(form.action);
        const operacao = rota?.[1] && operacoes[rota[1].toLowerCase()];
        if (!operacao) continue;
        form.addEventListener('submit', async event => {
            if (event.defaultPrevented) return;
            event.preventDefault();
            if (!form.checkValidity() || form.getAttribute('aria-busy') === 'true') return;
            const botao = event.submitter ?? form.querySelector('button[type="submit"]');
            const dados = new FormData(form, event.submitter);
            dados.delete('__RequestVerificationToken');
            const campos = Object.fromEntries(dados);
            const [metodo, caminho, corpo, mensagem] = operacao;
            aviso.hidden = true;
            form.setAttribute('aria-busy', 'true');
            botao.disabled = true;
            try {
                const resposta = await chamarApi(base, 'admin/' + caminho(rota[2]), metodo, corpo(campos, form));
                const resultado = resposta.status === 200 ? await resposta.json() : null;
                guardarAvisoGestao(mensagem(campos, resultado));
                location.reload();
            } catch (erro) {
                if (erro.status === 401) {
                    location.assign(base + 'novo/admin/acesso');
                } else {
                    aviso.textContent = erro.status ? erro.message : 'Não foi possível concluir a operação. Tente novamente.';
                    aviso.classList.remove('alert-success');
                    aviso.classList.add('alert-danger');
                    aviso.hidden = false;
                    aviso.focus();
                }
            } finally {
                form.removeAttribute('aria-busy');
                botao.disabled = false;
            }
        });
    }
}

iniciar();
