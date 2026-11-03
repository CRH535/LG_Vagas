# Integração do LG_Vagas com Supabase

O projeto usa o pacote `Supabase` 8.5.1 para as APIs do Supabase e o pacote
`Npgsql` 10.0.3 para acesso direto ao PostgreSQL. Ele está configurado para o
projeto `xvkowermbihkqslcgwzo` durante o desenvolvimento.

## Abrir no Visual Studio

1. Extraia o arquivo ZIP.
2. Abra `LG_Vagas.slnx` no Visual Studio.
3. Aguarde a restauração dos pacotes NuGet.
4. Execute com `F5` ou `Ctrl+F5`.
5. Abra `/api/supabase/status` no endereço local mostrado pelo Visual Studio.

Exemplo:

```text
https://localhost:7023/api/supabase/status
```

Uma conexão válida retorna:

```json
{
  "conectado": true,
  "statusHttp": 200,
  "projeto": "xvkowermbihkqslcgwzo",
  "mensagem": "LG_Vagas conectado ao Supabase."
}
```

Esse teste valida a URL e a chave publicável. Para testar a conexão direta com
o PostgreSQL, configure a senha conforme a próxima seção e abra:

```text
https://localhost:7023/api/database/status
```

## Configurar a senha do banco com segurança

Não coloque a senha do PostgreSQL no GitHub. No Visual Studio:

1. Clique com o botão direito no projeto `LG_Vagas`.
2. Selecione **Gerenciar Segredos do Usuário**.
3. Substitua o conteúdo pelo JSON abaixo e troque `SUA_SENHA` pela senha do
   banco exibida no painel do Supabase.

```json
{
  "ConnectionStrings": {
    "SupabasePostgres": "Host=db.xvkowermbihkqslcgwzo.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=SUA_SENHA;SSL Mode=Require;Trust Server Certificate=false"
  }
}
```

O User Secrets fica armazenado fora da pasta do projeto e não é enviado ao
GitHub.

Se a conexão direta falhar por falta de IPv6 na sua rede, abra **Connect** no
Supabase, escolha **Session pooler** e use o host, a porta e o usuário mostrados
nessa opção no mesmo segredo.

## Onde está a configuração

Para desenvolvimento, a URL e a chave publicável estão em:

```text
LG_Vagas/appsettings.Development.json
```

A chave começa com `sb_publishable_` e não possui privilégios administrativos.
Nunca substitua essa chave por uma chave `sb_secret_` ou `service_role` em um
arquivo que possa ser enviado ao GitHub.

## Produção

Em produção, defina as variáveis abaixo no servidor em vez de colocar valores
no `appsettings.json`:

```text
Supabase__Url
Supabase__PublishableKey
ConnectionStrings__SupabasePostgres
```

O uso de dois sublinhados é a forma padrão do ASP.NET Core representar a seção
`Supabase` das configurações.
