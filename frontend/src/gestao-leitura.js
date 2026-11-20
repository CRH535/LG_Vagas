import { dataLocal, elemento, formularioPost, link, preencherLista } from './previa.js';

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
                const painel = elemento('div', 'alert alert-info', 'Pedido de ');
                painel.append(elemento('strong', '', pedido.tipo), ': ', elemento('strong', '', pedido.status), '.');
                if (pedido.observacao) painel.append(elemento('p', 'mb-0', 'Resposta: ' + pedido.observacao));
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
            busca('[data-previa-local]').textContent = `${dados.vaga.empresa} · ${dados.vaga.cidade ?? ''}`;
            busca('[data-previa-email]').textContent = dados.email ?? '';
            break;
        case 'solicitar':
            busca('[data-previa-titulo]').textContent = dados.titulo;
            break;
        case 'candidaturas': {
            const vazio = elemento('div');
            vazio.append(elemento('h2', '', 'Você ainda não enviou candidaturas'),
                elemento('p', '', 'Explore as vagas disponíveis para começar.'),
                link(base + 'novo/vagas', 'btn btn-primary', 'Explorar vagas'));
            preencherLista(lista('candidaturas'), dados.itens, item => candidatura(item, portal), vazio);
            break;
        }
        case 'anuncios':
            contagem('vagas', `Vagas publicadas (${dados.vagas.length})`);
            contagem('servicos', `Serviços publicados (${dados.servicos.length})`);
            preencherLista(lista('vagas'), dados.vagas, item => anuncio(item, portal, 'Vaga'), 'Você ainda não publicou vagas.');
            preencherLista(lista('servicos'), dados.servicos, item => anuncio(item, portal, 'Servico'),
                'Você ainda não publicou serviços.', 'lv-service-grid');
            break;
        case 'gerenciar':
            busca('[data-previa-titulo]').textContent = dados.vaga.titulo;
            busca('[data-previa-local]').textContent = `${dados.vaga.empresa} · ${dados.vaga.cidade ?? ''}`;
            contagem('candidaturas', `${dados.itens.length} candidatura(s)`);
            preencherLista(lista('candidaturas'), dados.itens, item => candidaturaRecebida(item, portal),
                'Nenhuma candidatura recebida até agora.');
            break;
        case 'solicitacoes':
            contagem('enviadas', `Solicitações enviadas (${dados.enviadas.length})`);
            contagem('recebidas', `Solicitações recebidas (${dados.recebidas.length})`);
            preencherLista(lista('enviadas'), dados.enviadas, item => solicitacao(item, portal, false), 'Nenhum serviço solicitado.');
            preencherLista(lista('recebidas'), dados.recebidas, item => solicitacao(item, portal, true), 'Nenhuma solicitação recebida.');
            break;
    }
}

function candidatura(item, portal) {
    const vaga = item.vaga;
    const href = portal + 'Vaga/' + vaga.id;
    const cartao = elemento('div', 'lv-list-card');
    const corpo = elemento('div', 'lv-list-body');
    const titulo = elemento('h3');
    titulo.append(link(href, '', vaga.titulo));
    const tags = elemento('div', 'lv-tags');
    tags.append(elemento('span', '', item.status));
    corpo.append(titulo, elemento('p', 'lv-quiet', `${vaga.empresa} · Inscrita em ${dataLocal(item.criadaEmUtc)}`), tags);
    cartao.append(elemento('div', 'lv-brand-icon', vaga.empresa.charAt(0).toUpperCase() || 'E'),
        corpo, link(href, 'btn btn-sm btn-outline-primary', 'Ver vaga'));
    if (item.podeCancelar) cartao.append(formularioPost(portal + 'CancelarCandidatura/' + item.id, 'Cancelar candidatura',
        { classe: 'btn-outline-danger btn-sm' }));
    return cartao;
}

function anuncio(item, portal, tipo) {
    const vaga = tipo === 'Vaga';
    const dados = vaga ? item.vaga : item.servico;
    const cartao = elemento('div', 'lv-panel');
    const acoes = elemento('div', 'd-flex flex-wrap gap-2');
    const nome = vaga ? 'vaga' : 'serviço';
    const editar = link(portal + 'Editar' + tipo + '/' + dados.id, 'btn btn-outline-primary btn-sm', 'Editar');
    if (vaga) acoes.append(link(portal + 'GerenciarVaga/' + dados.id, 'btn btn-primary btn-sm', 'Candidaturas'), editar);
    else acoes.append(editar, link(portal + 'MinhasSolicitacoes', 'btn btn-outline-primary btn-sm', 'Solicitações'));
    const alterar = formularioPost(portal + 'Alterar' + tipo + '/' + dados.id,
        item.status === 'published' ? 'Pausar' : item.status === 'draft' ? 'Publicar' : 'Reativar',
        { classe: 'btn-outline-secondary btn-sm', desabilitado: !item.podeAlterar });
    alterar.dataset.proximoStatus = item.status === 'published' ? 'paused' : 'published';
    acoes.append(alterar, formularioPost(portal + 'Excluir' + tipo + '/' + dados.id, 'Excluir ' + nome, {
        classe: 'btn-outline-danger btn-sm',
        confirmacao: `Retirar ${vaga ? 'esta' : 'este'} ${nome} de circulação? O histórico será preservado.`,
    }));
    cartao.append(elemento('h3', '', dados.titulo), elemento('p', 'lv-quiet',
        `${vaga ? dados.empresa : dados.categoria} · ${item.estado}`), acoes);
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

function candidaturaRecebida(item, portal) {
    const cartao = elemento('article', 'lv-panel');
    const estado = elemento('p', 'lv-quiet', `Enviada em ${dataLocal(item.criadaEmUtc, true)} · Status: `);
    estado.append(elemento('strong', '', item.status));
    cartao.append(elemento('h2', '', item.candidato), estado, elemento('p', 'lv-preline', item.mensagem),
        atualizarStatus(item, portal + 'StatusCandidatura/' + item.id, 'Atualizar status'));
    return cartao;
}

function solicitacao(item, portal, recebida) {
    const cartao = elemento('article', 'lv-panel');
    const titulo = elemento('h3');
    if (recebida) titulo.textContent = item.servico.titulo;
    else titulo.append(link(portal + 'Servico/' + item.servico.id, '', item.servico.titulo));
    const estado = elemento('p', '', 'Status: ');
    estado.append(elemento('strong', '', item.status), ' · ' + dataLocal(item.criadaEmUtc));
    cartao.append(titulo);
    if (recebida) cartao.append(elemento('p', '', 'Cliente: ' + item.cliente));
    cartao.append(estado, elemento('p', 'lv-preline', item.mensagem));
    if (recebida) cartao.append(atualizarStatus(item, portal + 'StatusServico/' + item.id, 'Atualizar'));
    return cartao;
}
