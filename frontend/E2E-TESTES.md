# Testes automatizados de navegação — LG Vagas

Os testes usam Playwright e precisam de uma instância local ou de homologação do LG Vagas.
Eles não devem ser executados diretamente em produção com contas ou anúncios reais.

## Preparar

1. Na pasta `frontend/e2e`, execute `npm install`.
2. Execute `npx playwright install chromium`.
3. Inicie o backend/site ASP.NET normalmente.
4. Em outro terminal, dentro de `frontend/e2e`, configure as variáveis de ambiente abaixo e execute `npm test`.

## Variáveis opcionais

- `E2E_BASE_URL`: endereço do site (padrão `https://localhost:7023`).
- `E2E_EMAIL` e `E2E_PASSWORD`: conta de candidato de teste.
- `E2E_APPROVED_EMAIL` e `E2E_APPROVED_PASSWORD`: conta de teste com permissão aprovada para publicar.
- `E2E_VAGA_ID`: identificador de uma vaga de teste aberta para candidatura.

Os testes que dependem de credenciais/IDs são marcados como ignorados quando as variáveis não são fornecidas. Use contas e anúncios descartáveis; não configure dados reais. O teste de publicação cria um anúncio identificável com prefixo `E2E` e a remoção manual após a execução é recomendada até que o fluxo de exclusão seja validado no ambiente de homologação.

## Cobertura inicial

- páginas públicas e ausência de rolagem horizontal;
- menu mobile;
- validação do formulário de cadastro;
- login com conta de teste;
- publicação de vaga por conta autorizada;
- candidatura em vaga de teste;
- recuperação do painel após falha temporária da API.

A suíte inclui publicação, edição e exclusão de vagas e serviços. Não se considera um teste aprovado enquanto não for executado contra a aplicação real.
