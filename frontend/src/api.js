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
    let resposta;
    try {
        resposta = await fetch(prefixo + caminho, { method: metodo, headers, body, cache: 'no-store' });
    } catch {
        throw Object.assign(new Error('Não foi possível conectar ao servidor. Verifique sua internet e tente novamente.'), { codigo: 'REDE' });
    }
    if (!resposta.ok) throw await erroDaApi(resposta);
    return resposta;
}

async function erroDaApi(resposta) {
    const problema = await resposta.json().catch(() => null);
    const erros = problema?.errors ? Object.values(problema.errors).flat().join(' ') : '';
    const mensagens = {
        400: 'Alguns dados não foram aceitos. Confira os campos destacados e tente novamente.',
        401: 'Entre na sua conta para continuar.',
        403: 'Sua conta não tem permissão para esta operação.',
        404: 'Este conteúdo não está mais disponível. Atualize a página e tente novamente.',
        408: 'O servidor demorou para responder. Tente novamente.',
        422: 'Confira os dados informados e corrija os campos antes de enviar.',
        500: 'Ocorreu um erro no servidor. Aguarde alguns instantes e tente novamente.',
        502: 'O serviço está temporariamente indisponível. Tente novamente em instantes.',
        503: 'O serviço está em manutenção ou sobrecarregado. Tente novamente em instantes.',
        413: 'Envie um PDF de até 2 MiB.',
        429: 'Muitas tentativas. Aguarde antes de continuar.',
    };
    const mensagem = erros || problema?.detail || problema?.title || mensagens[resposta.status] ||
        'Não foi possível concluir a operação. Confira sua conexão e tente novamente.';
    return Object.assign(new Error(mensagem), { status: resposta.status });
}
