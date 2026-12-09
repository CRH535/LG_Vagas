import { chamarApi } from './api.js';
import { cartaoVaga } from './cartoes.js';

const pagina = document.querySelector('[data-conta-previa]');
const { contaPrevia: tela, contaBase: base } = pagina.dataset;
const aviso = pagina.querySelector('#conta-previa-aviso');
const procurar = seletor => pagina.querySelector(seletor);
const api = (caminho, metodo, dados) => chamarApi(base, caminho, metodo, dados);

for (const link of pagina.querySelectorAll('[data-conta-link]')) {
    link.href = base + link.dataset.contaLink;
}

function informar(mensagem, erro = false) {
    aviso.textContent = mensagem;
    aviso.classList.toggle('alert-danger', erro);
    aviso.classList.toggle('alert-success', !erro);
    aviso.hidden = false;
}

function pedirLogin() {
    location.assign(base + 'novo/entrar?' + new URLSearchParams({ returnUrl: location.pathname + location.search }));
}

function tratarErro(erro) {
    if (erro.status === 401 && !['login', 'admin', 'cadastro'].includes(tela)) pedirLogin();
    else informar(erro.message || 'Não foi possível conectar ao servidor. Verifique sua internet e tente novamente.', true);
}

function campos(form) {
    const dados = new FormData(form);
    dados.delete('__RequestVerificationToken');
    return dados;
}

function json(form) {
    const dados = Object.fromEntries(campos(form));
    for (const campo of form.querySelectorAll('input[type=checkbox][name]')) dados[campo.name] = campo.checked;
    return dados;
}

function ligarFormulario(form, enviar) {
    form.addEventListener('submit', async event => {
        if (event.defaultPrevented) return;
        event.preventDefault();
        if (!form.checkValidity() || form.getAttribute('aria-busy') === 'true') return;
        const botao = event.submitter ?? form.querySelector('button[type=submit]');
        botao.disabled = true;
        const rotulo = botao.textContent;
        botao.textContent = 'Aguarde…';
        form.setAttribute('aria-busy', 'true');
        aviso.hidden = true;
        if (tela === 'perfil') form.after(aviso);
        try { await enviar(form); }
        catch (erro) { tratarErro(erro); }
        finally {
            form.removeAttribute('aria-busy');
            botao.disabled = false;
            botao.textContent = rotulo;
        }
    });
}

function mostrarPerfil(dados) {
    procurar('[data-conta-nome]').textContent = dados.nome;
    procurar('[data-conta-email]').textContent = dados.email || '—';
    procurar('[data-perfil-iniciais]').textContent = dados.nome.trim().split(/\s+/u)
        .slice(0, 2).map(palavra => palavra.charAt(0)).join('').toUpperCase();
    for (const campo of pagina.querySelectorAll('[data-perfil-texto]')) {
        const texto = dados.perfil[campo.dataset.perfilTexto]?.trim();
        campo.textContent = texto || campo.dataset.vazio || '';
        campo.hidden = !texto && campo.dataset.vazio === undefined;
    }

    const habilidades = (dados.perfil.competencias ?? '').split(/[,;\r\n]/u)
        .map(habilidade => habilidade.trim()).filter(Boolean);
    for (const lista of pagina.querySelectorAll('[data-perfil-habilidades]')) {
        lista.replaceChildren(...habilidades.map(habilidade => {
            const item = document.createElement('li');
            item.textContent = habilidade;
            return item;
        }));
    }
    for (const mensagem of pagina.querySelectorAll('[data-perfil-habilidades-vazio]')) {
        mensagem.hidden = habilidades.length > 0;
    }

    const publico = dados.temPerfil && dados.perfil.publico;
    const visibilidade = procurar('[data-perfil-visibilidade]');
    visibilidade.dataset.publico = String(publico);
    visibilidade.textContent = publico ? 'Portfólio público' : 'Portfólio privado';
    visibilidade.hidden = false;
    procurar('[data-perfil-compartilhar]').hidden = !publico;
    if (!publico) {
        procurar('[data-perfil-compartilhar-opcoes]').hidden = true;
        procurar('[data-perfil-copia-status]').hidden = true;
    }

    const form = procurar('#editar-perfil');
    for (const campo of form.querySelectorAll('input[name]:not([type=hidden]), textarea[name]')) {
        const nome = campo.name.charAt(0).toLowerCase() + campo.name.slice(1);
        if (campo.type === 'checkbox') campo.checked = dados.perfil[nome] === true;
        else campo.value = dados.perfil[nome] ?? '';
    }
    const portfolio = procurar('[data-meu-portfolio]');
    portfolio.href = base + 'novo/portfolio/' + encodeURIComponent(dados.usuarioId);
    portfolio.classList.toggle('d-none', !dados.temPerfil);
    procurar('[data-perfil-ausente]').hidden = dados.temPerfil;
    const curriculo = procurar('[data-meu-curriculo]');
    curriculo.href = base + 'api/v1/me/curriculo';
    curriculo.classList.toggle('d-none', !dados.temCurriculo);
    form.hidden = false;
    procurar('[data-upload-form]').hidden = false;
    for (const fotoForm of pagina.querySelectorAll('[data-foto-form]')) fotoForm.hidden = false;
    for (const removerForm of pagina.querySelectorAll('[data-foto-remover]')) removerForm.hidden = false;
}

async function iniciar() {
    switch (tela) {
        case 'login':
            if (new URLSearchParams(location.search).get('confirmacao') === 'pendente') {
                informar('Confira seu e-mail para confirmar o cadastro. Depois, entre com seu e-mail e senha.');
            }
            ligarFormulario(procurar('form'), async form => {
                const { destino } = await (await api('auth/sessao', 'POST', json(form))).json();
                location.assign(destino ?? base + 'novo/conta');
            });
            break;
        case 'admin':
            ligarFormulario(procurar('form'), async form => {
                await api('auth/sessao-admin', 'POST', json(form));
                location.assign(base + 'novo/admin');
            });
            break;
        case 'cadastro':
            ligarFormulario(procurar('form'), async form => {
                const resposta = await api('auth/cadastro', 'POST', json(form));
                location.assign(base + (resposta.status === 202 ? 'novo/entrar?confirmacao=pendente' : 'novo/conta'));
            });
            break;
        case 'conta': {
            const conta = await (await api('auth/sessao')).json();
            procurar('[data-conta-nome]').textContent = `Olá, ${conta.nome}!`;
            procurar('[data-conta-email]').textContent = conta.email ?? '';
            if (new URLSearchParams(location.search).get('senha') === 'alterada') informar('Sua senha foi alterada.');
            ligarFormulario(procurar('form'), async () => {
                await api('auth/sessao', 'DELETE');
                location.assign(base);
            });
            break;
        }
        case 'senha':
            ligarFormulario(procurar('form'), async form => {
                await api('auth/senha', 'PUT', json(form));
                location.assign(base + 'novo/conta?senha=alterada');
            });
            break;
        case 'perfil':
            mostrarPerfil(await (await api('me/perfil')).json());
            ligarFormulario(procurar('#editar-perfil'), async form => {
                mostrarPerfil(await (await api('me/perfil', 'PUT', json(form))).json());
                informar('Seu perfil foi atualizado.');
            });
            ligarFormulario(procurar('[data-upload-form]'), async form => {
                await api('me/curriculo', 'PUT', campos(form));
                form.reset();
                procurar('[data-meu-curriculo]').classList.remove('d-none');
                informar('Currículo salvo. Somente você pode baixá-lo.');
            });
            for (const form of pagina.querySelectorAll('[data-foto-form]')) {
                ligarFormulario(form, async item => {
                    const tipo = form.dataset.fotoForm;
                    const arquivo = item.querySelector('input[type=file]').files[0];
                    if (arquivo.size > 2 * 1024 * 1024)
                        throw Object.assign(new Error('A imagem deve ter até 2 MiB.'), { status: 413 });
                    await api('me/fotos/' + tipo, 'PUT', campos(item));
                    item.reset();
                    document.querySelectorAll(`[data-foto-exibicao="${tipo}"]`).forEach(imagem => {
                        imagem.src = base + 'api/v1/me/fotos/' + tipo + '?v=' + Date.now();
                    });
                    informar('Foto atualizada.');
                });
            }
            for (const form of pagina.querySelectorAll('[data-foto-remover]')) {
                ligarFormulario(form, async () => {
                    const tipo = form.dataset.fotoRemover;
                    await api('me/fotos/' + tipo, 'DELETE');
                    document.querySelectorAll(`[data-foto-exibicao="${tipo}"]`).forEach(imagem => {
                        imagem.hidden = true;
                        imagem.removeAttribute('src');
                        imagem.parentElement.querySelector('span')?.removeAttribute('hidden');
                    });
                    informar('Foto removida.');
                });
            }
            break;
        case 'favoritos': {
            const { itens } = await (await api('me/favoritos')).json();
            procurar('[data-favoritos-total]').textContent = itens.length;
            procurar('[data-favoritos-vazio]').hidden = itens.length !== 0;
            procurar('[data-favoritos]').append(...itens.map(vaga => cartaoVaga(vaga, base + 'novo/vagas/')));
            break;
        }
    }
}

iniciar().catch(tratarErro);
