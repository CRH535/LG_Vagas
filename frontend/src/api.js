export async function chamarApi(base, caminho, metodo = 'GET', dados) {
    const prefixo = base + 'api/v1/';
    const headers = { Accept: 'application/json' };
    if (metodo !== 'GET') {
        const csrf = await fetch(prefixo + 'auth/csrf', { headers, cache: 'no-store' });
        if (!csrf.ok) throw await erroDaApi(csrf);
        headers.RequestVerificationToken = (await csrf.json()).token;
    }
    let body = dados;
    if (dados !== undefined && !(dados instanceof FormData)) {
        headers['Content-Type'] = 'application/json';
        body = JSON.stringify(dados);
    }
    const resposta = await fetch(prefixo + caminho, { method: metodo, headers, body, cache: 'no-store' });
    if (!resposta.ok) throw await erroDaApi(resposta);
    return resposta;
}

async function erroDaApi(resposta) {
    const problema = await resposta.json().catch(() => null);
    const erros = problema?.errors ? Object.values(problema.errors).flat().join(' ') : '';
    const mensagens = {
        400: 'Não foi possível validar a solicitação. Atualize a página e tente novamente.',
        401: 'Entre na sua conta para continuar.',
        403: 'Sua conta não tem permissão para esta operação.',
        404: 'O recurso solicitado não está disponível.',
        413: 'Envie um PDF de até 2 MiB.',
        429: 'Muitas tentativas. Aguarde antes de continuar.',
    };
    const mensagem = erros || problema?.detail || mensagens[resposta.status] ||
        'Não foi possível concluir a operação. Tente novamente.';
    return Object.assign(new Error(mensagem), { status: resposta.status });
}
