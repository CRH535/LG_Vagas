import { dataLocal, elemento, formularioPost, link, preencherLista } from './previa.js';

export function renderizarAdmin(pagina, base, dados) {
    const busca = seletor => pagina.querySelector(seletor);
    const lista = nome => busca(`[data-previa-lista="${nome}"]`);
    const admin = base + 'Admin/';
    switch (pagina.dataset.previaTela) {
        case 'resumo':
            for (const nome of ['usuarios', 'vagas', 'servicos']) {
                busca(`[data-previa-total="${nome}"]`).textContent = dados[nome];
            }
            preencherLista(lista('permissoes'), dados.solicitacoes, item => permissao(item, admin),
                'Nenhuma solicitação encontrada.');
            break;
        case 'moderacao':
            busca('[data-previa-contagem="vagas"]').textContent = `Vagas dos usuários (${dados.vagas.length})`;
            busca('[data-previa-contagem="servicos"]').textContent = `Serviços dos usuários (${dados.servicos.length})`;
            preencherLista(lista('vagas'), dados.vagas, item => moderacao(item, admin, 'Vaga'), 'Nenhuma vaga real cadastrada.');
            preencherLista(lista('servicos'), dados.servicos, item => moderacao(item, admin, 'Servico'), 'Nenhum serviço real cadastrado.');
            break;
        case 'usuarios':
            busca('#busca').value = dados.busca ?? '';
            busca('[data-previa-total-contas]').textContent = dados.total;
            lista('usuarios').replaceChildren(...(dados.itens.length
                ? dados.itens.map(item => conta(item, admin, dados.usuarioAtualId))
                : [elemento('div', 'lv-empty', 'Nenhuma conta encontrada.')]));
            montarPaginacao(busca('[data-previa-paginacao]'), base, dados);
            break;
    }
}

function permissao(item, admin) {
    const painel = elemento('article', 'lv-panel adm-pending');
    const cabecalho = elemento('div', 'd-flex flex-wrap justify-content-between align-items-start gap-2');
    const detalhes = elemento('div');
    detalhes.append(elemento('h2', '', item.nome), elemento('p', 'lv-quiet',
        `Publicação de ${item.tipo.toLowerCase()} · ${dataLocal(item.criadaEmUtc)}`));
    const cor = item.status === 'Pendente' ? 'warning' : item.status === 'Aprovada' ? 'success' : 'secondary';
    cabecalho.append(detalhes, elemento('span', 'badge text-bg-' + cor, item.status));
    painel.append(cabecalho, elemento('p', 'lv-preline', item.justificativa));
    if (item.observacao) painel.append(elemento('p', 'lv-quiet', 'Observação: ' + item.observacao));
    if (item.status !== 'Pendente') return painel;

    const form = formularioPost(admin + 'Avaliar/' + item.id, 'Aprovar', { classe: 'btn-success' });
    form.className = 'd-flex flex-wrap gap-2 align-items-center';
    const aprovar = form.querySelector('button');
    aprovar.name = 'decisao';
    aprovar.value = 'Aprovada';
    const recusar = elemento('button', 'btn btn-outline-danger', 'Recusar');
    recusar.type = 'submit';
    recusar.name = 'decisao';
    recusar.value = 'Recusada';
    const campo = elemento('input', 'form-control lv-flex-input');
    campo.type = 'text';
    campo.name = 'observacao';
    campo.id = 'observacao-' + item.id;
    campo.maxLength = 500;
    campo.placeholder = 'Observação (opcional)';
    const rotulo = elemento('label', 'visually-hidden', 'Observação sobre a solicitação');
    rotulo.htmlFor = campo.id;
    form.prepend(rotulo, campo);
    form.append(recusar);
    painel.append(form);
    return painel;
}

function moderacao(item, admin, tipo) {
    const vaga = tipo === 'Vaga';
    const dados = vaga ? item.vaga : item.servico;
    const nome = vaga ? 'vaga' : 'serviço';
    const painel = elemento('article', 'lv-panel d-flex flex-wrap align-items-center justify-content-between gap-2');
    const resumo = elemento('div');
    resumo.append(elemento('strong', '', dados.titulo), elemento('div', 'lv-quiet',
        `${vaga ? dados.empresa : dados.profissional} · ${item.estado}`));
    const acoes = elemento('div', 'd-flex flex-wrap align-items-center gap-2');
    const mudar = formularioPost(admin + 'Moderacao' + tipo + '/' + dados.id,
        item.status === 'published' ? 'Pausar' : item.status === 'draft' ? 'Publicar' : 'Reativar', {
            classe: 'btn-outline-secondary btn-sm', desabilitado: !item.podeAlterar,
        });
    mudar.dataset.adminStatus = item.status === 'published' ? 'paused' : 'published';
    acoes.append(mudar, formularioPost(admin + 'Excluir' + tipo + '/' + dados.id, 'Excluir ' + nome, {
        classe: 'btn-outline-danger btn-sm',
        confirmacao: `Retirar ${vaga ? 'esta' : 'este'} ${nome} de circulação? O histórico de ${vaga ? 'candidaturas' : 'solicitações'} será preservado.`,
    }));
    painel.append(resumo, acoes);
    return painel;
}

function conta(item, admin, usuarioAtualId) {
    const painel = elemento('article', 'lv-panel d-flex justify-content-between align-items-center flex-wrap gap-3');
    const resumo = elemento('div');
    resumo.append(elemento('h2', 'mb-1', item.nome), elemento('div', 'lv-quiet', item.email),
        elemento('span', 'badge mt-2 text-bg-' + (item.administrador ? 'info' : 'secondary'), item.administrador ? 'Administrador' : 'Usuário'),
        ' ', elemento('span', 'badge mt-2 text-bg-' + (item.ativa ? 'success' : 'warning'),
            item.exclusaoPendente ? 'Exclusão pendente' : item.ativa ? 'Ativa' : 'Desativada'));
    painel.append(resumo);
    if (item.administrador || item.id === usuarioAtualId) return painel;

    const acoes = elemento('div', 'd-flex flex-wrap gap-2');
    if (!item.exclusaoPendente) {
        const formulario = formularioPost(admin + (item.ativa ? 'DesativarUsuario' : 'ReativarUsuario') + '/' + item.id,
            item.ativa ? 'Desativar conta' : 'Reativar conta', {
                classe: item.ativa ? 'btn-outline-secondary btn-sm' : 'btn-outline-primary btn-sm',
                confirmacao: item.ativa
                    ? 'Desativar esta conta e retirar seus anúncios de circulação? Os dados serão preservados.'
                    : 'Reativar esta conta, preservando seus dados e permissões? Anúncios retirados de circulação continuarão assim.',
            });
        formulario.dataset.accountState = '';
        const confirmacao = elemento('input');
        confirmacao.type = 'hidden';
        confirmacao.name = 'confirmacao';
        confirmacao.value = item.ativa ? 'DESATIVAR' : 'REATIVAR';
        formulario.prepend(confirmacao);
        acoes.append(formulario);
    }
    const excluir = elemento('button', 'btn btn-danger btn-sm',
        item.exclusaoPendente ? 'Retomar exclusão permanente' : 'Excluir permanentemente');
    excluir.type = 'button';
    excluir.dataset.bsToggle = 'modal';
    excluir.dataset.bsTarget = '#delete-account-modal';
    excluir.dataset.accountName = item.nome;
    excluir.dataset.accountId = item.id;
    excluir.dataset.accountAction = admin + 'ExcluirPermanentemente/' + item.id;
    acoes.append(excluir);
    painel.append(acoes);
    return painel;
}

function montarPaginacao(nav, base, dados) {
    if (dados.totalPaginas <= 1) return;
    const href = pagina => base + 'novo/admin/Usuarios?' + new URLSearchParams({ busca: dados.busca ?? '', pagina });
    const classe = 'btn btn-outline-secondary';
    if (dados.pagina > 1) nav.append(link(href(dados.pagina - 1), classe, 'Anterior'));
    nav.append(elemento('span', 'align-self-center', `Página ${dados.pagina} de ${dados.totalPaginas}`));
    if (dados.pagina < dados.totalPaginas) nav.append(link(href(dados.pagina + 1), classe, 'Próxima'));
    nav.hidden = false;
}
