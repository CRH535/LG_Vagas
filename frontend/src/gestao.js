import { renderizarGestao } from './gestao-leitura.js';
import { carregarPrevia } from './previa.js';
import { chamarApi } from './api.js';
import { guardarAvisoGestao, mostrarAvisoGestao } from './gestao-aviso.js';

const pagina = document.querySelector('[data-gestao-previa]');
const base = pagina.dataset.gestaoBase;
const aviso = pagina.querySelector('[data-gestao-aviso]');
const gestao = 'novo/gestao/';
const meusAnuncios = gestao + 'MeusAnuncios';
const candidaturas = gestao + 'Candidaturas';
const solicitacoes = gestao + 'MinhasSolicitacoes';
const nestaPagina = location.pathname + location.search;
const caminhoSemBase = url => url.pathname.slice(base.length);
const rotasGestao = new Set(['publicarvaga', 'publicarservico', 'editarvaga', 'editarservico',
    'meusanuncios', 'gerenciarvaga', 'candidaturas', 'candidatar', 'solicitarpermissao',
    'solicitarservico', 'minhassolicitacoes']);

function rotaPortal(url) {
    if (url.origin !== location.origin || !url.pathname.startsWith(base)) return null;
    return /^portal(?:\/(\w+)(?:\/([a-f\d-]+))?)?$/i.exec(caminhoSemBase(url));
}

const operacoes = {
    publicarvaga: {
        metodo: 'POST', rota: () => 'vagas',
        destino: (_, criado) => base + 'novo/vagas/' + criado.id,
        mensagem: 'Vaga publicada com sucesso.',
    },
    publicarservico: {
        metodo: 'POST', rota: () => 'servicos',
        destino: (_, criado) => base + 'novo/servicos/' + criado.id,
        mensagem: 'Serviço publicado com sucesso.',
    },
    editarvaga: {
        metodo: 'PUT', rota: id => 'vagas/' + id, destino: () => base + meusAnuncios,
        mensagem: 'Vaga atualizada no banco.',
    },
    editarservico: {
        metodo: 'PUT', rota: id => 'servicos/' + id, destino: () => base + meusAnuncios,
        mensagem: 'Serviço atualizado.',
    },
    alterarvaga: {
        metodo: 'PATCH', rota: id => 'vagas/' + id + '/status',
        corpo: estadoPublicacao, mensagem: 'Estado da vaga atualizado.',
    },
    alterarservico: {
        metodo: 'PATCH', rota: id => 'servicos/' + id + '/status',
        corpo: estadoPublicacao, mensagem: 'Estado do serviço atualizado.',
    },
    excluirvaga: {
        metodo: 'DELETE', rota: id => 'vagas/' + id, semCorpo: true,
        mensagem: 'Vaga retirada de circulação. O histórico de candidaturas foi preservado.',
    },
    excluirservico: {
        metodo: 'DELETE', rota: id => 'servicos/' + id, semCorpo: true,
        mensagem: 'Serviço retirado de circulação. As solicitações existentes foram preservadas.',
    },
    solicitarpermissao: {
        metodo: 'POST', rota: () => 'me/permissoes',
        mensagem: 'Pedido enviado à administração. Você poderá publicar após a aprovação.',
    },
    candidatar: {
        metodo: 'POST', rota: id => 'vagas/' + id + '/candidaturas', destino: () => base + candidaturas,
        corpo: (campos, form) => {
            const arquivo = form.querySelector('[name="curriculo"]')?.files[0];
            if (!arquivo) return { mensagem: campos.mensagem };
            const dados = new FormData();
            dados.set('mensagem', campos.mensagem ?? '');
            dados.set('curriculo', arquivo);
            return dados;
        },
        mensagem: 'Candidatura registrada com sucesso.',
    },
    statuscandidatura: {
        metodo: 'PATCH', rota: id => 'candidaturas/' + id + '/status',
        mensagem: 'Status salvo e disponível para o candidato.',
    },
    cancelarcandidatura: {
        metodo: 'POST', rota: id => 'candidaturas/' + id + '/cancelamento', semCorpo: true,
        mensagem: 'Candidatura cancelada. O registro permanece no seu histórico.',
    },
    solicitarservico: {
        metodo: 'POST', rota: id => 'servicos/' + id + '/solicitacoes', destino: () => base + solicitacoes,
        mensagem: 'Solicitação enviada ao prestador pelo portal.',
    },
    statusservico: {
        metodo: 'PATCH', rota: id => 'solicitacoes/' + id + '/status',
        mensagem: 'Solicitação atualizada.',
    },
};

function estadoPublicacao(_, form) {
    return { status: form.dataset.proximoStatus };
}

function redirecionarFormulario(erro) {
    const [recurso, id] = pagina.dataset.previaApi.split('/');
    const tela = pagina.dataset.previaTela;
    const candidaturaIndisponivel = tela === 'candidatar' && [400, 409].includes(erro.status);
    const solicitacaoIndisponivel = tela === 'solicitar' && erro.status === 400;
    if (!candidaturaIndisponivel && !solicitacaoIndisponivel) return false;
    location.assign(base + 'novo/' + recurso + '/' + id);
    return true;
}

async function iniciar() {
    const pronta = await carregarPrevia(pagina, base, aviso,
        dados => renderizarGestao(pagina, base, dados), 'novo/entrar', redirecionarFormulario);
    if (!pronta) return;

    for (const link of pagina.querySelectorAll('a[href]')) {
        const url = new URL(link.href);
        const rota = rotaPortal(url);
        if (!rota) continue;
        const [, acao = 'Index', id] = rota;
        const nome = acao.toLowerCase();
        if (rotasGestao.has(nome)) link.href = base + gestao + acao + (id ? '/' + id : '') + url.search;
        else if (nome === 'vaga' && id) link.href = base + 'novo/vagas/' + id;
        else if (nome === 'servico' && id) link.href = base + 'novo/servicos/' + id;
        else if (['vagas', 'servicos'].includes(nome)) link.href = base + 'novo/' + nome + url.search;
        else if (nome === 'index') link.href = base + 'novo/portal';
    }

    mostrarAvisoGestao(aviso);

    for (const form of pagina.querySelectorAll('form[method="post"]')) {
        const rota = rotaPortal(new URL(form.action));
        const operacao = rota?.[1] && operacoes[rota[1].toLowerCase()];
        if (!operacao) continue;
        form.addEventListener('submit', async event => {
            if (event.defaultPrevented) return;
            event.preventDefault();
            if (!form.checkValidity() || form.getAttribute('aria-busy') === 'true') return;
            const botao = event.submitter ?? form.querySelector('button[type="submit"]');
            const dados = new FormData(form);
            dados.delete('__RequestVerificationToken');
            const campos = Object.fromEntries(dados);
            const corpo = operacao.semCorpo ? undefined : operacao.corpo?.(campos, form) ?? campos;
            aviso.hidden = true;
            form.setAttribute('aria-busy', 'true');
            botao.disabled = true;
            try {
                const resp = await chamarApi(base, operacao.rota(rota[2]), operacao.metodo, corpo);
                const criado = resp.status === 201 ? await resp.json() : null;
                guardarAvisoGestao(operacao.mensagem);
                location.assign(operacao.destino?.(campos, criado) ?? nestaPagina);
            } catch (erro) {
                if (erro.status === 401) {
                    location.assign(base + 'novo/entrar?' + new URLSearchParams({ returnUrl: nestaPagina }));
                } else {
                    aviso.textContent = erro.message || 'Não foi possível concluir a operação. Verifique sua conexão e tente novamente.';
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
