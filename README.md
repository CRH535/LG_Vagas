# LG Vagas

Plataforma de empregos e serviços em ASP.NET Core MVC/Razor .NET 10, com EF Core/Npgsql, Supabase PostgreSQL e Supabase Auth.

A aplicação usa o esquema existente do projeto Supabase LG_Vagas. Perfis profissionais, vagas, empresas, permissões de publicação, candidaturas, vagas salvas, serviços, solicitações e currículos têm persistência real e autorização no banco por RLS.

A versão integrada e refatorada está na branch `polimento`; a branch `db` foi preservada. Veja o [relatório de polimento e validação](RELATORIO_POLIMENTO_1_0.md).

## Executar localmente

Requer o SDK .NET 10 e acesso ao projeto Supabase já configurado. Para baixar esta versão:

```powershell
git clone --branch polimento https://github.com/CRH535/LG_Vagas.git
cd LG_Vagas
```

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

## Colocar o site online

O Supabase hospeda o banco, a autenticação e a Edge Function. O site MVC precisa de uma hospedagem que execute **ASP.NET Core .NET 10**. Este roteiro usa Windows Server com IIS; GitHub Pages hospeda arquivos estáticos e não executa este backend.

### 1. Gerar os arquivos de publicação

Na raiz do repositório, em uma máquina com SDK .NET 10:

```powershell
dotnet restore .\LG_Vagas\LG_Vagas\LG_Vagas.csproj --locked-mode
dotnet publish .\LG_Vagas\LG_Vagas\LG_Vagas.csproj -c Release --no-restore -o .\output\publish
```

Envie o **conteúdo** de `output/publish` para a pasta do site no servidor, por exemplo `C:\Sites\LGVagas`. Inclua o `web.config` gerado. A pasta `output` é ignorada pelo Git; o servidor recebe o artefato publicado, sem bancos locais, chaves de desenvolvimento ou `.env`. Configure separadamente o `.env` privado no servidor, como descrito abaixo.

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

Em atualizações, preserve os segredos e o diretório privado de dados; pare o site durante a substituição dos arquivos publicados e inicie novamente. Mantenha o artefato anterior para rollback. Falhas de inicialização devem ser investigadas nos logs do IIS/ASP.NET; nunca resolva removendo RLS ou usando credenciais privilegiadas no site.

**Estado desta entrega:** publicação dos arquivos validada localmente. O envio à branch `polimento` não cria hospedagem nem configura domínio, IIS ou Supabase de produção.

## Documentação e testes

- [Relatório técnico e evidências](RELATORIO_INTEGRACAO_SUPABASE.md)
- [Auditoria de banco e correção de login](RELATORIO_AUDITORIA_LOGIN.md)
- [Reativação e exclusão permanente de contas](RELATORIO_CICLO_CONTAS.md)
- [Auditoria e limpeza aprovada do banco](AUDITORIA_LIMPEZA_BANCO.md)
- [Exemplo de variáveis sem credenciais](.env.example)
- [Migrações versionadas](supabase/migrations)
- [Testes PostgreSQL/RLS](tests/LG_Vagas.SupabaseTests/Program.cs)
- [Restauração do fixture local](tests/supabase/Restore-LocalFixture.ps1)

Projeto escolar desenvolvido em equipe, preservando a arquitetura MVC, as telas e o conteúdo visual existente.
