import { dataLocal, elemento, formularioPost, link, preencherLista } from './previa.js';
import { renderizarCandidaturas } from './candidaturas.js';

export function renderizarGestao(pagina, base, dados) {
    const busca = seletor => pagina.querySelector(seletor);
    const lista = nome => busca(`[data-previa-lista="${nome}"]`);
    const contagem = (nome, texto) => { busca(`[data-previa-contagem="${nome}"]`).textContent = texto; };
    const tela = pagina.dataset.previaTela;
    const portal = base + 'Portal/';

    switch (tela) {
        case 'publicacao':
            if (!dados.podePublicar) {
                location.replace(base + 'novo/gestao/SolicitarPermissao?' + new URLSearchParams({ tipo: dados.tipo }));
                return false;
            }
            break;
        case 'permissao':
            if (dados.pedido) {
                const pedido = dados.pedido;
                const painel = elemento('div', 'permissao-estado');
                painel.dataset.estado = pedido.status.toLowerCase();
                painel.setAttribute('role', 'status');
                painel.append(elemento('span', '', 'Pedido de ' + pedido.tipo), elemento('strong', '', pedido.status));
                if (pedido.observacao) painel.append(elemento('p', '', 'Resposta: ' + pedido.observacao));
                busca('[data-previa-pedido]').replaceChildren(painel);
            }
            break;
        case 'edicao':
            for (const campo of busca('[data-previa-conteudo] form').elements) {
                if (!campo.name || campo.type === 'hidden' || campo.type === 'submit') continue;
                const chave = campo.name.charAt(0).toLowerCase() + campo.name.slice(1);
                if (Object.hasOwn(dados, chave)) campo.value = dados[chave] ?? '';
            }
            break;
        case 'candidatar':
            busca('[data-previa-titulo]').textContent = dados.vaga.titulo;
            busca('[data-previa-empresa]').textContent = dados.vaga.empresa;
            busca('[data-previa-marca]').textContent = dados.vaga.empresa?.trim().charAt(0).toUpperCase() || 'E';
            busca('[data-previa-cidade]').textContent = dados.vaga.cidade || 'A combinar';
            busca('[data-previa-modalidade]').textContent = dados.vaga.modalidade;
            busca('[data-previa-contrato]').textContent = dados.vaga.tipoContrato;
            if (dados.vaga.faixaSalarial) busca('[data-previa-salario]').textContent = dados.vaga.faixaSalarial;
            else busca('[data-previa-salario-linha]').remove();
            busca('[data-previa-email]').textContent = dados.email ?? '';
            break;
        case 'solicitar':
            busca('[data-previa-titulo]').textContent = dados.titulo;
            break;
        case 'candidaturas':
            renderizarCandidaturas(pagina, base, dados.itens);
            break;
        case 'anuncios':
            busca('[data-anuncios-total="vagas"]').textContent = dados.vagas.length;
            busca('[data-anuncios-total="servicos"]').textContent = dados.servicos.length;
            contagem('vagas', `Vagas publicadas (${dados.vagas.length})`);
            contagem('servicos', `Serviços publicados (${dados.servicos.length})`);
            preencherLista(lista('vagas'), dados.vagas, item => anuncio(item, portal, 'Vaga'), 'Você ainda não publicou vagas.');
            preencherLista(lista('servicos'), dados.servicos, item => anuncio(item, portal, 'Servico'),
                'Você ainda não publicou serviços.');
            break;
        case 'gerenciar':
            busca('[data-previa-titulo]').textContent = dados.vaga.titulo;
            busca('[data-previa-local]').textContent = `${dados.vaga.empresa} · ${dados.vaga.cidade ?? ''}`;
            contagem('candidaturas', `${dados.itens.length} candidatura(s)`);
            preencherLista(lista('candidaturas'), dados.itens, item => candidaturaRecebida(item, portal, base),
                'Nenhuma candidatura recebida até agora.');
            break;
        case 'solicitacoes':
            busca('[data-solicitacoes-total="enviadas"]').textContent = dados.enviadas.length;
            busca('[data-solicitacoes-total="recebidas"]').textContent = dados.recebidas.length;
            contagem('enviadas', `Solicitações enviadas (${dados.enviadas.length})`);
            contagem('recebidas', `Solicitações recebidas (${dados.recebidas.length})`);
            preencherLista(lista('enviadas'), dados.enviadas, item => solicitacao(item, portal, false), 'Nenhum serviço solicitado.');
            preencherLista(lista('recebidas'), dados.recebidas, item => solicitacao(item, portal, true), 'Nenhuma solicitação recebida.');
            break;
    }
}

function anuncio(item, portal, tipo) {
    const vaga = tipo === 'Vaga';
    const dados = vaga ? item.vaga : item.servico;
    const cartao = elemento('article', 'lv-panel anuncio-cartao');
    const acoes = elemento('div', 'anuncio-acoes');
    const nome = vaga ? 'vaga' : 'serviço';
    const editar = link(portal + 'Editar' + tipo + '/' + dados.id, 'btn btn-outline-primary btn-sm', 'Editar');
    if (vaga) acoes.append(link(portal + 'GerenciarVaga/' + dados.id, 'btn btn-primary btn-sm', 'Candidaturas'), editar);
    else acoes.append(editar, link(portal + 'MinhasSolicitacoes', 'btn btn-primary btn-sm', 'Solicitações'));
    const alterar = formularioPost(portal + 'Alterar' + tipo + '/' + dados.id,
        item.status === 'published' ? 'Pausar' : item.status === 'draft' ? 'Publicar' : 'Reativar',
        { classe: 'btn-outline-secondary btn-sm', desabilitado: !item.podeAlterar });
    alterar.dataset.proximoStatus = item.status === 'published' ? 'paused' : 'published';
    acoes.append(alterar, formularioPost(portal + 'Excluir' + tipo + '/' + dados.id, 'Excluir ' + nome, {
        classe: 'btn-outline-danger btn-sm',
        confirmacao: `Retirar ${vaga ? 'esta' : 'este'} ${nome} de circulação? O histórico será preservado.`,
    }));
    const topo = elemento('div', 'anuncio-cartao-topo');
    const informacoes = elemento('div');
    const status = elemento('span', 'anuncio-status', item.estado);
    status.dataset.status = item.podeAlterar ? item.status : 'blocked';
    informacoes.append(elemento('span', 'anuncio-tipo', vaga ? 'Vaga' : 'Serviço'),
        elemento('h3', '', dados.titulo),
        elemento('p', 'lv-quiet', vaga ? dados.empresa : dados.categoria));
    topo.append(informacoes, status);
    cartao.append(topo, acoes);
    return cartao;
}

function atualizarStatus(item, rota, label) {
    const form = formularioPost(rota, 'Salvar', { desabilitado: item.opcoes.length === 0 });
    form.className = 'd-flex flex-wrap gap-2 align-items-center';
    const rotulo = elemento('label', '', label);
    const select = elemento('select', 'form-select lv-select-inline');
    select.id = 'status-' + item.id;
    select.name = 'status';
    select.required = true;
    select.disabled = item.opcoes.length === 0;
    rotulo.htmlFor = select.id;
    for (const opcao of item.opcoes) {
        const option = elemento('option', '', opcao);
        option.value = opcao;
        option.selected = item.status === opcao;
        select.append(option);
    }
    form.prepend(rotulo, select);
    return form;
}

function candidaturaRecebida(item, portal, base) {
    const cartao = elemento('article', 'lv-panel');
    const estado = elemento('p', 'lv-quiet', `Enviada em ${dataLocal(item.criadaEmUtc, true)} · Status: `);
    estado.append(elemento('strong', '', item.status));
    cartao.append(elemento('h2', '', item.candidato), estado, elemento('p', 'lv-preline', item.mensagem));
    if (item.temCurriculo)
        cartao.append(link(base + 'api/v1/candidaturas/' + item.id + '/curriculo', 'btn btn-outline-primary btn-sm mb-3', 'Baixar currículo enviado'));
    cartao.append(atualizarStatus(item, portal + 'StatusCandidatura/' + item.id, 'Atualizar status'));
    return cartao;
}

function solicitacao(item, portal, recebida) {
    const cartao = elemento('article', 'lv-panel solicitacao-cartao');
    const topo = elemento('div', 'solicitacao-cartao-topo');
    const informacoes = elemento('div');
    const titulo = elemento('h3');
    if (recebida) titulo.textContent = item.servico.titulo;
    else titulo.append(link(portal + 'Servico/' + item.servico.id, '', item.servico.titulo));
    const detalhe = recebida ? 'Cliente: ' + item.cliente + ' · ' + dataLocal(item.criadaEmUtc) : dataLocal(item.criadaEmUtc);
    informacoes.append(elemento('span', 'solicitacao-tipo', recebida ? 'Recebida' : 'Enviada'),
        titulo, elemento('p', 'solicitacao-data', detalhe));
    topo.append(informacoes, elemento('span', 'solicitacao-status', item.status));
    cartao.append(topo, elemento('p', 'lv-preline solicitacao-mensagem', item.mensagem));
    if (recebida) {
        const atualizar = atualizarStatus(item, portal + 'StatusServico/' + item.id, 'Atualizar status');
        atualizar.className = 'solicitacao-atualizar';
        cartao.append(atualizar);
    }
    return cartao;
}
