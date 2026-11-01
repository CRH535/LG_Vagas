# LG_Vagas
Projeto escolar desenvolvido em equipe por aproximadamente 12 integrantes, utilizando a arquitetura MVC (Model-View-Controller). O objetivo é aplicar, na prática, conceitos de desenvolvimento de software, organização de código, versionamento com Git/GitHub e trabalho colaborativo.


Aplicação web em **ASP.NET Core MVC (.NET 10)** para divulgação de vagas, candidatura a oportunidades e prestação de serviços profissionais. A autenticação é gerenciada pelo ASP.NET Core Identity; os dados locais são armazenados em **SQLite**.

## Funcionalidades

- Cadastro, login, encerramento de sessão e alteração de senha.
- Perfis de usuários, vagas de emprego, candidaturas e vagas salvas.
- Publicação de vagas e serviços mediante autorização do administrador.
- **Edição, encerramento e exclusão definitiva de vagas pelo próprio autor.**
- Edição, pausa e exclusão definitiva de serviços pelo próprio autor.
- Acompanhamento de candidaturas e solicitações de serviços.
- **Administração**: acesso separado por e-mail e senha, painel de indicadores e aprovações, busca e exclusão de contas comuns, pausa e exclusão de vagas e serviços, inclusive os anúncios de demonstração.
- Tema **escuro como padrão**, com botão para alternar para o tema claro. A preferência fica guardada no navegador.
- Testes de persistência e exclusão em banco temporário, executáveis também pelo GitHub Actions.

## Estrutura

```text
LG_Vagas/
├── .github/workflows/   # Compilação e testes no GitHub
├── LG_Vagas/
│   ├── LG_Vagas.slnx
│   └── LG_Vagas/
│       ├── Controllers/  # Endpoints MVC
│       ├── Data/         # Identity, SQLite, inicialização e exclusão
│       ├── Models/       # Entidades e formulários
│       ├── Views/        # Páginas Razor
│       ├── wwwroot/      # CSS, JavaScript e bibliotecas
│       └── App_Data/     # Bancos locais (ignorados pelo Git)
├── tests/                # Testes de persistência
├── .gitignore
└── README.md
```

## Requisitos

- SDK do **.NET 10**.
- Windows, Linux ou macOS.
- Acesso à internet para restaurar os pacotes do NuGet na primeira instalação.

## Instalação e execução

Abra o PowerShell na pasta que contém este README:

```powershell
cd .\LG_Vagas
dotnet restore .\LG_Vagas.slnx
dotnet build .\LG_Vagas.slnx
dotnet run --project .\LG_Vagas\LG_Vagas.csproj --launch-profile https
```

Acesse **https://localhost:7023** (ou a porta indicada no terminal). Para confiar no certificado de desenvolvimento, se necessário:

```powershell
dotnet dev-certs https --trust
```

### Administrador local padrão

**Somente para o ambiente de desenvolvimento executado na própria máquina:**

| Campo | Valor |
|---|---|
| E-mail | `admin@lgvagas.local` |
| Senha inicial | `AdminLocal#2026!` |
| Entrada por credenciais | `/Admin/Acesso` |
| Área administrativa | `/Admin` |
| Gerenciar usuários | `/Admin/Usuarios` |
| Moderar anúncios | `/Admin/Moderacao` |

Ao iniciar em **Development**, uma conta administrativa local é criada caso ainda não exista. A opção **Administração** aparece para visitantes sem sessão e para administradores autenticados. Depois que uma conta comum entra no sistema, a opção desaparece do menu. O painel continua protegido no servidor, mesmo que alguém tente abrir a URL diretamente. Clique nele, preencha as credenciais e você será levado ao painel, onde há três seções: Visão geral e aprovações, Gerenciar usuários e Vagas e serviços. Caso entre pelo botão comum **Entrar** com uma conta administradora, também será redirecionado ao painel. O endereço `/Admin` redireciona usuários sem permissão para `/Admin/Acesso`. A senha é protegida pelo hash do Identity no banco SQLite. O código impede o login da conta local em produção e restringe a autenticação dela a acessos locais durante o desenvolvimento. **Não exponha uma aplicação configurada em Development na internet.**

Após o primeiro acesso, entre em **Minha conta → Alterar senha**. Sua alteração é preservada em novas inicializações. Para desativar a criação automática da conta local, altere `AdminBootstrap:EnableLocalAdmin` para `false` em `appsettings.Development.json`.

Para provisionar um administrador próprio em ambiente de produção, configure **dois segredos externos ao Git**: `AdminBootstrap__Email` e `AdminBootstrap__Password`. Não inclua credenciais em `appsettings.json`, commits ou imagens do repositório. Configure a aplicação para usar **Production**, HTTPS e armazenamento persistente. A conta padrão `admin@lgvagas.local` não pode ser utilizada como administrador de produção.


### Identidade visual da página inicial

O banner inicial utiliza a imagem `wwwroot/images/cidade-lago.webp`, com o símbolo e a marca em `wwwroot/images/logo-banner.png` (PNG com transparência). O texto e os botões da página são editados em `Views/Home/Index.cshtml`; o layout responsivo do banner está em `wwwroot/css/portal.css`. O aviso ilustrativo foi retirado apenas da página inicial; anúncios demonstrativos continuam identificados nas listagens.

## Como usar o sistema

**Contas comuns:** entre em `Criar conta`, preencha nome, e-mail e senha (12 ou mais caracteres, maiúscula, minúscula e número). Em **Meus anúncios** você poderá editar, pausar, reabrir ou excluir anúncios que publicou. Para publicar pela primeira vez, solicite autorização e aguarde a aprovação do administrador.

**Administradores:** clique em **Administração** ou acesse `/Admin/Acesso` para informar suas credenciais. Após autenticar, a área `/Admin` exibe os indicadores e aprovações. Contas comuns não conseguem entrar no painel. Acesse `/Admin` para avaliar solicitações. Em **Gerenciar usuários** é possível pesquisar por nome ou e-mail e excluir contas comuns, com confirmação digitando `EXCLUIR`. Esta tela não permite excluir a própria conta ou outro administrador. Em **Moderação** é possível pausar, reabrir ou excluir anúncios de qualquer autor.

### Excluir vagas e serviços de exemplo

Entre como administrador e abra **Administração → Excluir exemplos** (ou `/Admin/Moderacao#exemplos`).
Os anúncios fictícios aparecem agrupados na seção **Vagas e serviços de exemplo**, com dois tipos de exclusão:

- **Excluir exemplo:** remove somente o anúncio escolhido, após confirmação.
- **Excluir todos os exemplos:** remove todas as vagas e todos os serviços marcados como demonstração, sem excluir anúncios reais.

A exclusão é registrada no SQLite e os exemplos **não voltam após reiniciar o aplicativo**, pois a inclusão automática ocorre somente quando o banco do portal ainda não existe no primeiro acesso local em Development. Quando o banco já existe, ele não é preenchido novamente. Ao criar um banco completamente novo, os exemplos serão criados uma única vez em Development. Em Production, não há inclusão automática de exemplos. Faça backup de `App_Data` antes de excluir registros importantes.

A **exclusão definitiva de vaga** remove candidaturas e registros de vagas salvas associados. A **exclusão de serviço** remove seus pedidos. A **exclusão de conta** apaga seus anúncios, perfis, permissões, candidaturas, salvos e pedidos relacionados. Faça backup antes de testar exclusões com dados importantes.

O encerramento de vaga ou a pausa de serviço, ao contrário da exclusão, preserva os históricos.

## Logotipo principal

O cabeçalho, as páginas de cadastro/login e o acesso administrativo utilizam automaticamente o arquivo `LG_Vagas/LG_Vagas/wwwroot/images/logo-principal.png`, quando ele estiver disponível. Se não houver essa imagem, a marca textual **LG Vagas** aparece normalmente, sem arquivos quebrados. O projeto não altera as cores, os contornos ou as proporções da imagem original.

Para ativar a arte oficial, coloque o PNG com esse nome no caminho indicado e publique-o junto com o código. Nenhuma imagem de marca foi inventada ou substituída nesta versão.

## Bancos de dados e backup

Dois arquivos são criados automaticamente em `LG_Vagas/LG_Vagas/App_Data/`:

- `lgvagas-auth.db`: usuários, papéis, senhas com hash do Identity.
- `lgvagas-portal.db`: vagas, serviços, perfis, candidaturas e solicitações.

Esses arquivos **não fazem parte do repositório**. Para atualizar a partir da V3, pare o aplicativo, copie a pasta `App_Data` para local seguro e só então copie os dois bancos para a nova instalação. A inicialização aplica a atualização do esquema do portal sobre bancos conhecidos. Teste a migração **numa cópia** antes de executar com dados reais.

**Limitação técnica:** como o Identity e o portal usam arquivos SQLite separados, a exclusão de conta ocorre em duas operações que não formam uma única transação distribuída. O aplicativo registra em log uma falha de limpeza, caso ocorra. Antes de publicar em ambiente de produção, considere consolidar a persistência ou implementar um processo de conciliação e recuperação.

## Roteiro de validação do administrador

1. Com o servidor executando em `Development` no próprio computador, abra `/Admin/Acesso` sem login e entre com o administrador local.
2. Confirme que o painel `/Admin` exibe os indicadores e as ações de **Gerenciar usuários** e **Vagas e serviços**.
3. Cadastre um usuário comum e entre com ele: confirme que **Administração** desapareceu do menu. Mesmo acessando `/Admin` diretamente, essa conta não pode abrir o painel. Depois saia da conta e confirme que o link **Administração** volta a aparecer para visitantes.
4. Entre como administrador e confirme que o menu **Administração** leva diretamente ao painel. Aprove um pedido de publicação, pause e reabra um anúncio de teste, e use **Gerenciar usuários** para procurar a conta de teste.
5. Para exclusões definitivas, utilize somente dados de teste e faça um backup de `App_Data` antes.
6. Repita o acesso ao painel pelo link direto `/Admin`, sem sessão, e confirme o redirecionamento para `/Admin/Acesso`.

## Testes

Na raiz que contém este README:

```powershell
dotnet restore .\tests\LG_Vagas.SmokeTests\LG_Vagas.SmokeTests.csproj
dotnet run --project .\tests\LG_Vagas.SmokeTests\LG_Vagas.SmokeTests.csproj
```

O teste usa um banco temporário, verifica criação, persistência, atualização, exclusão de vagas e serviços, limpeza de registros de contas e compatibilidade de esquema. Ele não acessa seus bancos de uso diário.

Também é recomendável testar manualmente: cadastro, login, solicitação de publicação, aprovação, criação da vaga, edição pelo autor, candidatura por outra conta, exclusão da vaga, gerenciamento de usuários, alternância de tema e persistência após reiniciar o servidor.

## Publicação no GitHub

Utilize uma branch própria e abra um Pull Request para revisão, especialmente se o repositório é compartilhado:

```powershell
git switch -c feat/admin-exclusao-tema
git add .
git commit -m "feat: adiciona gestao de usuarios, exclusao e tema escuro"
git push -u origin feat/admin-exclusao-tema
```

O `.gitignore` exclui dados SQLite, configurações privadas e arquivos de build/IDE. Não inclua cópias de banco ou credenciais próprias nos commits. Pacotes sob `wwwroot/lib` mantêm seus avisos de licença originais.

## Preparação para uso público

Esta entrega fornece as funções de administração, anúncios, perfil e candidaturas, mas não substitui a homologação final. Execute `dotnet build`, os testes automatizados e os testes de fluxo completo em uma instalação local antes de publicar. Para produção, configure hospedagem segura, backups, SMTP para recuperação de senha, confirmação de e-mail, regras de privacidade/LGPD, logs e observabilidade, limites de requisições e procedimentos de recuperação e restauração de dados.

