import { test, expect } from '@playwright/test';

const email = process.env.E2E_EMAIL;
const password = process.env.E2E_PASSWORD;
const publisherEmail = process.env.E2E_APPROVED_EMAIL;
const publisherPassword = process.env.E2E_APPROVED_PASSWORD;

async function entrar(page, usuario, senha) {
    await page.goto('/Account/Login');
    await page.locator('input[name="Email"]').fill(usuario);
    await page.locator('input[name="Senha"]').fill(senha);
    await page.getByRole('button', { name: 'Entrar' }).click();
    await expect(page).not.toHaveURL(/Account\/Login/i);
}

test.describe('LG Vagas — navegação e responsividade', () => {
    test('páginas públicas carregam e não criam rolagem horizontal', async ({ page }) => {
        for (const rota of ['/', '/novo/vagas', '/novo/servicos']) {
            await page.goto(rota);
            await expect(page.locator('body')).toBeVisible();
            const largura = await page.evaluate(() => ({
                viewport: document.documentElement.clientWidth,
                pagina: document.documentElement.scrollWidth,
            }));
            expect(largura.pagina, `rolagem horizontal em ${rota}`).toBeLessThanOrEqual(largura.viewport + 1);
        }
    });

    test('navegação principal permanece acessível no mobile', async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto('/');

    const nav = page.getByRole('navigation', { name: /navegação principal/i });
    await expect(nav).toBeVisible();

    for (const nome of ['Início', 'Perfil', 'Vagas', 'Serviços']) {
        await expect(nav.getByRole('link', { name: new RegExp(nome, 'i') })).toBeVisible();
    }

    const dimensoes = await page.evaluate(() => ({
        larguraDocumento: document.documentElement.scrollWidth,
        larguraTela: document.documentElement.clientWidth
    }));

    expect(dimensoes.larguraDocumento).toBeLessThanOrEqual(dimensoes.larguraTela);
});

    test('formulário de login permanece utilizável em viewport mobile', async ({ page, isMobile }) => {
        test.skip(!isMobile, 'Teste exclusivo para viewport mobile.');
        await page.goto('/Account/Login');
        const emailInput = page.locator('input[name="Email"]');
        const senhaInput = page.locator('input[name="Senha"]');
        const entrarButton = page.getByRole('button', { name: 'Entrar' });
        await expect(emailInput).toBeVisible();
        await expect(senhaInput).toBeVisible();
        await expect(entrarButton).toBeVisible();
        const dimensoes = await Promise.all([emailInput, senhaInput, entrarButton].map(el => el.evaluate(node => {
            const rect = node.getBoundingClientRect();
            return { width: rect.width, height: rect.height, right: rect.right };
        })));
        for (const item of dimensoes) {
            expect(item.width).toBeGreaterThan(0);
            expect(item.height).toBeGreaterThanOrEqual(40);
            expect(item.right).toBeLessThanOrEqual(await page.evaluate(() => document.documentElement.clientWidth) + 1);
        }
    });

    test('cadastro apresenta validação para dados obrigatórios', async ({ page }) => {
        await page.goto('/Account/Register');
        await page.getByRole('button', { name: 'Criar minha conta' }).click();
        await expect(page.locator('input[name="NomeCompleto"]')).toBeVisible();
        await expect(page.locator('input[name="Email"]')).toBeVisible();
        await expect(page.locator('input[name="Senha"]')).toBeVisible();
        await expect(page).toHaveURL(/Register/i);
    });

    test('login com conta de teste', async ({ page }) => {
        test.skip(!email || !password, 'Defina E2E_EMAIL e E2E_PASSWORD para testar login real.');
        await entrar(page, email, password);
    });

    test('fluxo de publicação, edição e exclusão com conta autorizada', async ({ page }) => {
        test.skip(!publisherEmail || !publisherPassword,
            'Defina E2E_APPROVED_EMAIL e E2E_APPROVED_PASSWORD de uma conta autorizada para publicar.');
        await entrar(page, publisherEmail, publisherPassword);
        await page.goto('/novo/gestao/PublicarVaga');
        await expect(page.getByRole('heading', { name: /publicar nova vaga/i })).toBeVisible();
        const identificador = `E2E ${Date.now()}`;
        await page.locator('[name="Titulo"]').fill(identificador);
        await page.locator('[name="Empresa"]').fill('Empresa de teste LG Vagas');
        await page.locator('[name="Cidade"]').fill('Lagoa Grande');
        await page.locator('[name="Descricao"]').fill('Anúncio criado automaticamente para teste e posterior remoção.');
        await page.locator('[name="Requisitos"]').fill('Teste automatizado');
        await page.getByRole('button', { name: 'Publicar vaga' }).click();
        await expect(page.getByText(identificador)).toBeVisible({ timeout: 15000 });
        await page.goto('/novo/gestao/MeusAnuncios');
        const anuncio = page.locator('[data-previa-lista="vagas"] article').filter({ hasText: identificador });
        await expect(anuncio).toBeVisible();
        await anuncio.getByRole('link', { name: 'Editar' }).click();
        await expect(page.getByRole('heading', { name: /editar vaga/i })).toBeVisible();
        await page.locator('[name="Titulo"]').fill(identificador + ' editada');
        await page.getByRole('button', { name: 'Salvar alterações' }).click();
        await expect(page.getByText(/Vaga atualizada/i)).toBeVisible({ timeout: 15000 });
        const anuncioEditado = page.locator('[data-previa-lista="vagas"] article').filter({ hasText: identificador + ' editada' });
        await expect(anuncioEditado).toBeVisible();
        page.once('dialog', dialog => dialog.accept());
        await anuncioEditado.getByRole('button', { name: /excluir vaga/i }).click();
        await expect(page.getByText(/Você ainda não publicou vagas|Vagas publicadas \(0\)/i)).toBeVisible({ timeout: 15000 });
    });

    test('publicação, edição e exclusão de serviço por conta autorizada', async ({ page }) => {
        test.skip(!publisherEmail || !publisherPassword,
            'Defina E2E_APPROVED_EMAIL e E2E_APPROVED_PASSWORD de uma conta autorizada para publicar.');
        await entrar(page, publisherEmail, publisherPassword);
        await page.goto('/novo/gestao/PublicarServico');
        await expect(page.getByRole('heading', { name: /publicar novo serviço/i })).toBeVisible();
        const identificador = `E2E Serviço ${Date.now()}`;
        await page.locator('[name="Titulo"]').fill(identificador);
        await page.locator('[name="Categoria"]').selectOption({ label: 'Tecnologia' });
        await page.locator('[name="Cidade"]').fill('Lagoa Grande');
        await page.locator('[name="Descricao"]').fill('Serviço criado automaticamente para teste e posterior remoção.');
        await page.getByRole('button', { name: 'Publicar serviço' }).click();
        await expect(page.getByText(identificador)).toBeVisible({ timeout: 15000 });
        await page.goto('/novo/gestao/MeusAnuncios');
        const anuncio = page.locator('[data-previa-lista="servicos"] article').filter({ hasText: identificador });
        await expect(anuncio).toBeVisible();
        await anuncio.getByRole('link', { name: 'Editar' }).click();
        await expect(page.getByRole('heading', { name: /editar serviço/i })).toBeVisible();
        await page.locator('[name="Titulo"]').fill(identificador + ' editado');
        await page.getByRole('button', { name: 'Salvar alterações' }).click();
        await expect(page.getByText(/Serviço atualizado/i)).toBeVisible({ timeout: 15000 });
        const anuncioEditado = page.locator('[data-previa-lista="servicos"] article').filter({ hasText: identificador + ' editado' });
        await expect(anuncioEditado).toBeVisible();
        page.once('dialog', dialog => dialog.accept());
        await anuncioEditado.getByRole('button', { name: /excluir serviço/i }).click();
        await expect(page.getByText(/Você ainda não publicou serviços|Serviços publicados \(0\)/i)).toBeVisible({ timeout: 15000 });
    });

    test('catálogo de vagas oferece nova tentativa após falha da API', async ({ page }) => {
        let chamadas = 0;
        await page.route('**/api/v1/vagas**', async route => {
            chamadas++;
            if (chamadas === 1) {
                await route.fulfill({ status: 503, contentType: 'application/problem+json', body: JSON.stringify({ title: 'Serviço indisponível' }) });
                return;
            }
            await route.continue();
        });
        await page.goto('/novo/vagas');
        const tentar = page.locator('#erro-vagas').getByRole('button', { name: 'Tentar novamente' });
        await expect(tentar).toBeVisible();
        await tentar.click();
        await expect(page.locator('#erro-vagas')).toBeHidden({ timeout: 15000 });
        expect(chamadas).toBeGreaterThanOrEqual(2);
    });

    test('painel oferece nova tentativa quando a API falha temporariamente', async ({ page }) => {
        let chamadas = 0;
        await page.route('**/api/v1/portal/resumo', async route => {
            chamadas++;
            if (chamadas === 1) {
                await route.fulfill({ status: 503, contentType: 'application/problem+json', body: JSON.stringify({ title: 'Serviço temporariamente indisponível' }) });
                return;
            }
            await route.continue();
        });
        await page.goto('/');
        const tentar = page.getByRole('button', { name: 'Tentar novamente' });
        await expect(tentar).toBeVisible();
        await tentar.click();
        await expect(page.locator('[data-painel-estado]')).toBeHidden({ timeout: 15000 });
        expect(chamadas).toBeGreaterThanOrEqual(2);
    });
});

test.describe('LG Vagas — candidatura', () => {
    test('candidato identifica candidatura já registrada', async ({ page }) => {
        test.skip(!email || !password || !process.env.E2E_VAGA_ID,
            'Defina E2E_EMAIL, E2E_PASSWORD e E2E_VAGA_ID.');

        await entrar(page, email, password);
        await page.goto(`/novo/vagas/${process.env.E2E_VAGA_ID}`);

        await expect(page.locator('main')).toContainText(
            /Você já se candidatou a esta vaga/i,
            { timeout: 15000 }
        );

        await expect(
            page.getByRole('link', {
                name: 'Ver minhas candidaturas',
                exact: true
            })
        ).toBeVisible();
    });
});
