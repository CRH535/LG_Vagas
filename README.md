# LG Vagas

Plataforma de empregos e serviços com frontend JavaScript, API HTTP em ASP.NET Core .NET 10 e backend integrado ao Supabase PostgreSQL e ao Supabase Auth por EF Core/Npgsql e HTTP.

A aplicação usa o esquema existente do projeto Supabase LG_Vagas. Perfis profissionais, vagas, empresas, permissões de publicação, candidaturas, vagas salvas, serviços, solicitações e currículos têm persistência real e autorização no banco por RLS.

A migração para a API está na branch `feat/frontend-api`, criada a partir de `polimento`.
O [relatório de polimento](RELATORIO_POLIMENTO_1_0.md) registra a integração anterior com Supabase.

## Estrutura

```text
frontend/                     JavaScript e templates compilados com Vite
LG_Vagas/LG_Vagas/
  Api/                        Contratos HTTP em /api/v1
  Aplicacao/                  Regras compartilhadas pelo backend
  Data/                       EF Core e contexto RLS das transações
  Services/                   Integrações com Supabase Auth e ciclo de contas
  Controllers/ e Views/       Layout e rotas MVC usadas na transição
  wwwroot/frontend/           Bundles gerados para o ASP.NET Core
supabase/                     Migrações e Edge Function de exclusão de contas
tests/LG_Vagas.SupabaseTests/  Testes de integração locais
```

O fluxo da navegação padrão é frontend → API HTTP → aplicação → Supabase.
Frontend e API são servidos na mesma origem e publicados juntos no IIS.

## Executar localmente

Requer Git, o SDK .NET 10, Node.js e acesso a um projeto Supabase configurado. Para baixar
a branch em outro computador, execute:

```powershell
git clone --branch feat/frontend-api https://github.com/CRH535/LG_Vagas.git
cd LG_Vagas
```

Configure o `.env` e siga os comandos de [execução do frontend](#executar-e-compilar-o-frontend)
na raiz do repositório.

### Configurar outro computador com .env

A conexão com o Supabase é configurada **somente pelo `.env`**. O arquivo é obrigatório e privado; cada computador precisa da sua cópia. Na raiz desta cópia do repositório, execute os comandos abaixo apenas se ainda não houver um `.env` preenchido:

```powershell
Copy-Item .env.example .env
notepad .env
```

### Onde pegar cada valor do .env

Entre no [painel do Supabase](https://supabase.com/dashboard) e abra o projeto que já contém os dados e o esquema do LG Vagas. Todos os valores devem pertencer a esse mesmo projeto.

| Campo no `.env` | Onde obter e o que preencher |
|---|---|
| `Supabase__Url` | No botão **Connect**, copie a **Project URL** exibida para a integração da aplicação. Use a URL HTTPS, como `https://REFERENCIA_DO_PROJETO.supabase.co`, sem acrescentar `/auth/v1` ou `/rest/v1`. |
| `Supabase__PublishableKey` | Em **Settings → API Keys**, copie a **Publishable key**, que começa com `sb_publishable_`. Ela também aparece no diálogo **Connect**. Este site exige esse formato. |
| `ConnectionStrings__SupabasePostgres` | Monte a conexão no formato mostrado abaixo usando os dados de **Connect → Session pooler**, a credencial restrita do backend e o certificado público. |

A localização da URL e das chaves está na [documentação oficial de API Keys](https://supabase.com/docs/guides/getting-started/api-keys). Para o banco, consulte [Connect to your database](https://supabase.com/docs/guides/database/connecting-to-postgres).

Dentro de `ConnectionStrings__SupabasePostgres`, cada parte significa:

| Parte da conexão | Onde obter / valor |
|---|---|
| `Host` | **Connect → Session pooler**: copie somente o hostname do pooler, sem `postgresql://`, usuário ou senha. |
| `Port` | `5432`, a porta do **Session pooler** usada por este projeto. |
| `Database` | `postgres`, o banco informado na conexão desse projeto. |
| `Username` | `lgvagas_runtime.REFERENCIA_DO_PROJETO`. A referência é o identificador do projeto exibido na URL do painel (`/project/REFERENCIA_DO_PROJETO`) e no usuário da conexão do pooler. Se o painel mostrar `postgres.REFERENCIA`, preserve a referência e use a role restrita `lgvagas_runtime`. |
| `Password` | A senha da role **`lgvagas_runtime`**, fornecida pelo responsável que provisionou essa credencial no banco. Ela não é a senha do login no site, da conta Supabase nem do usuário `postgres`, e não pode ser recuperada pela página de API Keys. Se você não a possui, solicite ao responsável pelo banco; criar essa role e definir sua senha é uma etapa administrativa separada. |
| `SSL Mode` | Mantenha `VerifyFull` para verificar o certificado e o nome do servidor. |
| `Root Certificate` | Mantenha `certs/supabase-ca.crt`, arquivo público que acompanha o repositório. Se o projeto usar outra CA, baixe a correspondente em **Database Settings → SSL Configuration**. Veja a [documentação de SSL](https://supabase.com/docs/guides/platform/ssl-enforcement). |

O `.env` preenchido tem este formato; substitua os marcadores pelos dados obtidos acima:

```dotenv
Supabase__Url=https://REFERENCIA_DO_PROJETO.supabase.co
Supabase__PublishableKey=sb_publishable_SUA_CHAVE
ConnectionStrings__SupabasePostgres='Host=HOST_DO_SESSION_POOLER;Port=5432;Database=postgres;Username=lgvagas_runtime.REFERENCIA_DO_PROJETO;Password=SENHA_DO_RUNTIME;SSL Mode=VerifyFull;Root Certificate=certs/supabase-ca.crt'
```

Mantenha a conexão entre aspas simples para preservar `$`, `#`, espaços e barras. Se a senha contiver uma aspa simples, use aspas duplas externas e escape `\`, `"` e `$` conforme a sintaxe dotenv. Um projeto Supabase vazio exige preparação do esquema, das políticas e da role antes de executar o site.

O certificado público `certs/supabase-ca.crt` acompanha o repositório. O caminho `Root Certificate=certs/supabase-ca.crt` é resolvido a partir da pasta do `.env`, sem depender do nome do usuário ou do diretório no outro computador. Se o projeto Supabase usar outra CA, substitua pelo certificado público correspondente.

Depois de salvar:

```powershell
dotnet restore .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --locked-mode
dotnet dev-certs https --trust
dotnet run --project .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --launch-profile https
```

Abra https://localhost:7023. Em Supabase Auth → URL Configuration, autorize `https://localhost:7023/Account/Login` nos Redirect URLs. Veja [o guia de configuração](LG_Vagas/LG_Vagas/SUPABASE-SETUP.md) para os outros endereços locais.

O site carrega primeiro o `.env` ao lado do `.csproj`; se ele não existir, usa o `.env` da raiz do repositório. A URL, a chave publicável e a conexão do banco precisam estar preenchidas nesse arquivo: User Secrets, `appsettings`, variáveis de ambiente e argumentos não fornecem nem substituem essas credenciais. O `.env` fica fora do Git e exige reiniciar o site após alterações. O perfil `https` já seleciona `Development`; não configure `ASPNETCORE_ENVIRONMENT` dentro do `.env`.

Esse procedimento executa o site no computador e usa o Supabase remoto. Para disponibilizar o site na internet, siga a seção de hospedagem abaixo. Nunca coloque credenciais no Git.

### Frontend com API

Acesse `https://localhost:7023/novo/portal` para navegar pela prévia. O frontend usa o layout e os
estilos existentes e carrega os dados pela API. As telas Razor em `/Portal` continuam disponíveis
e compartilham as consultas com os endpoints abaixo.

| Prévia | Endpoint GET |
|---|---|
| `/novo/portal` | `/api/v1/portal/resumo` |
| `/novo/vagas` | `/api/v1/vagas?busca=&modalidade=` |
| `/novo/vagas/{id}` | `/api/v1/vagas/{id}` |
| `/novo/servicos` | `/api/v1/servicos?busca=&categoria=` |
| `/novo/servicos/{id}` | `/api/v1/servicos/{id}` |
| `/novo/portfolio/{id}` | `/api/v1/portfolio/{id}` |

Para ver um portfólio privado na prévia, entre com a conta titular e use o mesmo identificador da
URL do portfólio Razor.

| Prévia da área pessoal | API sob `/api/v1` |
|---|---|
| `/novo/entrar` | `POST /auth/sessao` |
| `/novo/cadastro` | `POST /auth/cadastro` |
| `/novo/admin/acesso` | `POST /auth/sessao-admin` |
| `/novo/conta` | `GET /auth/sessao` e `DELETE /auth/sessao` |
| `/novo/conta/senha` | `PUT /auth/senha` |
| `/novo/perfil` | `GET` e `PUT /me/perfil`, `GET` e `PUT /me/curriculo` |
| `/novo/favoritos` e detalhe de vaga | `GET /me/favoritos`, `PUT` e `DELETE /me/favoritos/{id}` |

A prévia e o Razor compartilham o cookie de sessão. Cada operação de escrita na API envia o
token de `GET /auth/csrf` no cabeçalho `RequestVerificationToken`. O currículo usa multipart
no campo `arquivo` e está disponível somente para o titular. O retorno da confirmação de
e-mail continua em `/Account/Login`, conforme a configuração atual do Supabase.
As prévias de gestão sob `/novo/gestao` reaproveitam o layout e os formulários Razor.
O frontend carrega os dados iniciais e envia as alterações pela API na mesma origem. O link **Abrir a tela original**
volta ao fluxo MVC. Abra `/novo/portal` para acessar **Meus anúncios**, **Minhas candidaturas**
e **Serviços solicitados**.

| Gestão | Rotas sob `/api/v1` |
|---|---|
| Anúncios e permissões | `GET /me/anuncios`, `GET /me/permissoes?tipo=Vaga` e `POST /me/permissoes` |
| Publicação e manutenção | `POST /vagas` e `/servicos`, `GET /{recurso}/{id}/edicao`, `PUT` e `DELETE /{recurso}/{id}`, `PATCH /{recurso}/{id}/status` com `published` ou `paused` |
| Candidaturas | `GET /me/candidaturas`, `GET /vagas/{id}/formulario-candidatura`, `GET` e `POST /vagas/{id}/candidaturas`, `PATCH /candidaturas/{id}/status` e `POST /candidaturas/{id}/cancelamento` |
| Solicitações de serviço | `GET /servicos/{id}/formulario-solicitacao`, `POST /servicos/{id}/solicitacoes`, `GET /me/solicitacoes` e `PATCH /solicitacoes/{id}/status` |

Nas rotas de manutenção, `{recurso}` é `vagas` ou `servicos`. A retirada de circulação
preserva os históricos.

### Administração com API

Entre por `/novo/admin/acesso`. As telas administrativas reaproveitam o layout Razor e usam a
API para carregar o painel, a moderação e a lista de usuários e para enviar alterações.
As rotas originais em `/Admin` continuam acessíveis.
O acesso aos endpoints abaixo exige o papel Administrador.

| Prévia | API sob `/api/v1/admin` |
|---|---|
| `/novo/admin` | `GET /resumo` e `PATCH /permissoes/{id}` com decisão e observação |
| `/novo/admin/Moderacao` | `GET /moderacao`, `PATCH` e `DELETE /{recurso}/{id}`, `DELETE /exemplos` |
| `/novo/admin/Usuarios` | `GET /usuarios?busca=&pagina=`, `PATCH /usuarios/{id}/estado` e `POST /usuarios/{id}/exclusao` |

A moderação recebe o estado explícito `published` ou `paused`. Mudanças de estado da conta
exigem `DESATIVAR` ou `REATIVAR`. A exclusão permanente exige `EXCLUIR` e só confirma
sucesso após resposta positiva da Edge Function. As rotas administrativas de diagnóstico
continuam em `GET /api/supabase/status` e `GET /api/database/status`.

### Navegação padrão e reversão

A página inicial e o menu principal abrem as telas em `/novo`, que consomem a API em
`/api/v1` na mesma origem. O botão **Sair** do menu usa a API de sessão. As URLs originais
em `/Portal`, `/Account` e `/Admin` continuam atendendo links existentes e os formulários
Razor. O callback de confirmação de e-mail permanece em `/Account/Login`.

Para voltar a oferecer as telas Razor na página inicial e no menu, defina
`Frontend__UsarApiNaNavegacao=false` no `.env` privado do backend e reinicie a aplicação.
Esse ajuste também restaura o envio do botão **Sair** pelo formulário Razor. As telas em
`/novo` continuam acessíveis por seus endereços diretos. Para reativar a navegação pela API,
remova o ajuste ou defina-o como `true`.

### Executar e compilar o frontend

Com Node.js compatível com o Vite (20.19+ na linha 20 ou 22.12+ a partir da linha 22), execute na raiz:

```powershell
npm --prefix .\frontend ci
npm --prefix .\frontend run build
dotnet run --project .\LG_Vagas\LG_Vagas --launch-profile https
```

Para recompilar o frontend ao editar seus arquivos, execute `npm --prefix .\frontend run dev` em outro
terminal. O ASP.NET Core serve a prévia e a API pela mesma origem. As credenciais continuam no
`.env` privado do backend, conforme a seção anterior.

Para incluir o frontend no pacote IIS, compile-o **antes** do comando `dotnet publish`.
Os bundles são gerados em `wwwroot/frontend/` e seguem no mesmo pacote do ASP.NET Core.
Com um PostgreSQL de teste dedicado e `psql` no PATH, execute no mesmo terminal:

```powershell
.\tests\supabase\Restore-LocalFixture.ps1 -Port 55479
dotnet run --project .\tests\LG_Vagas.SupabaseTests -c Release -- --http
dotnet run --project .\tests\LG_Vagas.SupabaseTests -c Release -- --lifecycle
deno test .\supabase\functions\delete-account\index_test.ts
```

Use a porta do seu cluster de teste. O script de restauração cria um banco descartável,
define `LGVAGAS_TEST_POSTGRES` e roda a suíte PostgreSQL/RLS.

## Colocar o site online

O Supabase hospeda o banco, a autenticação e a Edge Function. O site MVC precisa de uma hospedagem que execute **ASP.NET Core .NET 10**. Este roteiro usa Windows Server com IIS; GitHub Pages hospeda arquivos estáticos e não executa este backend.

### 1. Gerar os arquivos de publicação

Na raiz do repositório, em uma máquina com SDK .NET 10 e Node.js:

```powershell
npm --prefix .\frontend ci
npm --prefix .\frontend run build
dotnet restore .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --locked-mode
dotnet publish .\LG_Vagas\LG_Vagas\LG_Vagas.csproj -c Release --no-restore -o .\output\publish-frontend-api
```

Use o **conteúdo** de `output/publish-frontend-api` como pacote do site, incluindo o `web.config`
gerado e a pasta `wwwroot/frontend`. A pasta `output` é ignorada pelo Git. Configure separadamente
o `.env` privado do servidor, como descrito abaixo.

### 2. Preparar a hospedagem

1. No servidor Windows, habilite o IIS e instale o [Hosting Bundle do .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). Se o IIS foi habilitado depois do bundle, repare a instalação do bundle.
2. Crie um Application Pool dedicado, como `LGVagas`, com **No Managed Code** e arquitetura compatível com o runtime instalado. Nas configurações avançadas, habilite **Load User Profile** para a proteção DPAPI das chaves.
3. Crie o site apontando para `C:\Sites\LGVagas` e associe esse pool. Dê à identidade `IIS AppPool\LGVagas` leitura/execução nessa pasta e escrita no diretório privado de dados indicado abaixo.
4. Aponte o DNS do domínio para o servidor e configure o binding HTTPS na porta 443 com certificado válido. Abra as portas públicas necessárias e mantenha o certificado renovado. Se aceitar HTTP, encaminhe para HTTPS.

O processo precisa de saída HTTPS para o Supabase e conexão PostgreSQL ao session pooler na porta 5432. O [guia oficial de IIS](https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0) detalha instalação, permissões e diagnóstico.

### 3. Configurar o ambiente de produção

Crie um `.env` privado ao lado de `LG_Vagas.dll`, por exemplo `C:\Sites\LGVagas\.env`. Preencha as chaves abaixo nesse arquivo, usando os dados do ambiente de produção. Permita leitura somente à identidade do site e aos administradores responsáveis; não o coloque em `wwwroot`. Recicle o pool após alterar a configuração.

| Chave no `.env` | Valor a configurar |
|---|---|
| `Supabase__Url` | `https://SEU_PROJETO.supabase.co` |
| `Supabase__PublishableKey` | Chave publicável `sb_publishable_...` do projeto |
| `ConnectionStrings__SupabasePostgres` | Conexão restrita no formato abaixo |
| `Storage__DataDirectory` | Pasta privada persistente, como `C:\ProgramData\LGVagas` |
| `AllowedHosts` | Seu domínio, por exemplo `vagas.exemplo.com.br` |

O ambiente do host deve ser `Production` na configuração do IIS (é o padrão do artefato publicado). Ele não é selecionado pelo `.env`.

Formato da conexão — substitua os marcadores no `.env` privado do servidor e mantenha o valor entre aspas:

```text
Host=SEU_SESSION_POOLER;Port=5432;Database=postgres;Username=lgvagas_runtime.REFERENCIA_DO_PROJETO;Password=SENHA_DO_RUNTIME;SSL Mode=VerifyFull;Root Certificate=C:\ProgramData\LGVagas\certs\supabase-ca.crt
```

Use o host do **session pooler** exibido no painel do projeto e a credencial restrita já provisionada; o site exige `lgvagas_runtime`, sem propriedade das tabelas ou BYPASSRLS. Copie a CA pública do projeto para o caminho informado e permita sua leitura pelo pool. Veja [TLS e credencial do backend](LG_Vagas/LG_Vagas/SUPABASE-SETUP.md#tls-e-credencial-do-backend).

O `.env` não é incluído automaticamente na publicação: configure e preserve esse arquivo separadamente no servidor. As credenciais de conexão são lidas exclusivamente dele. Não configure `postgres`, `service_role` ou chaves administrativas no MVC. A Edge Function guarda suas próprias credenciais privilegiadas no Supabase.

`Storage__DataDirectory` guarda o chaveiro que protege as sessões. Preserve e faça backup dessa pasta entre publicações, restrinja seu acesso e mantenha a identidade do pool estável. Não copie o chaveiro DPAPI de desenvolvimento para o servidor. Para várias instâncias, é necessário projetar um chaveiro compartilhado e proteção compatível; este roteiro considera uma instância IIS.

### 4. Ajustar o Supabase para o domínio público

Em **Authentication → URL Configuration** do projeto:

- Defina **Site URL** como `https://vagas.exemplo.com.br/Account/Login`.
- Adicione esse mesmo endereço completo aos **Redirect URLs** e salve cada bloco. Troque pelo seu domínio real; autorize separadamente os endereços locais caso ainda precise deles.
- Configure SMTP de produção e confirme o remetente para o envio de e-mails de cadastro.

O cadastro retorna a `/Account/Login`; após confirmar o e-mail, o usuário entra com e-mail e senha. Use caminhos exatos em produção, conforme o [guia de redirecionamentos do Supabase](https://supabase.com/docs/guides/auth/redirect-urls).

Este repositório usa um projeto Supabase existente. Confirme que as migrações versionadas já estão registradas e que a Edge Function `delete-account` está implantada nesse projeto. O site não cria o esquema na inicialização. Não reaplique SQL histórico manualmente; uma instalação em outro projeto exige preparar e validar o esquema completo e suas dependências, conforme [SUPABASE-SETUP.md](LG_Vagas/LG_Vagas/SUPABASE-SETUP.md#migrações).

### 5. Validar e atualizar

Acesse o domínio por HTTPS e confira: página inicial, cadastro com confirmação por e-mail, login de candidato e empregador, perfil, logout e páginas administrativas. Teste aprovação/publicação/candidatura com contas de homologação; use dados descartáveis para operações de exclusão. A permissão de publicar continua independente da permissão de entrar.

Abra também `/novo/portal` e `/novo/admin`. Confira que o IIS encaminha os verbos `PUT`, `PATCH`
e `DELETE` à aplicação. Se o IIS devolver 405 para esses verbos, verifique o Request Filtering e
eventuais conflitos com WebDAV. [Diagnóstico de HTTP 405 no IIS](https://learn.microsoft.com/en-us/troubleshoot/developer/webapps/iis/site-behavior-performance/http-error-405-website)

Em atualizações, preserve os segredos e o diretório privado de dados; pare o site durante a substituição dos arquivos publicados e inicie novamente. Mantenha o artefato anterior para rollback. Falhas de inicialização devem ser investigadas nos logs do IIS/ASP.NET; nunca resolva removendo RLS ou usando credenciais privilegiadas no site.

O cookie antiforgery exige HTTPS no ambiente `Production`. Valide o login e os formulários
na URL HTTPS do site. Após a validação local do pacote, homologue novamente no IIS de destino
com a configuração e o Supabase dessa hospedagem.

## Documentação e testes

- [Relatório técnico e evidências](RELATORIO_INTEGRACAO_SUPABASE.md)
- [Auditoria de banco e correção de login](RELATORIO_AUDITORIA_LOGIN.md)
- [Reativação e exclusão permanente de contas](RELATORIO_CICLO_CONTAS.md)
- [Auditoria e limpeza aprovada do banco](AUDITORIA_LIMPEZA_BANCO.md)
- [Exemplo de variáveis sem credenciais](.env.example)
- [Migrações versionadas](supabase/migrations)
- [Testes PostgreSQL/RLS](tests/LG_Vagas.SupabaseTests/Program.cs)
- [Restauração do fixture local](tests/supabase/Restore-LocalFixture.ps1)

Projeto escolar desenvolvido em equipe.
