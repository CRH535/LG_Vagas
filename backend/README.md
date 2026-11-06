# Backend LG Vagas

API REST em Node.js/Express, PostgreSQL e Supabase Auth/Storage. O backend é independente do projeto MVC existente e não requer mudanças no frontend.

## Requisitos e instalação

- Node.js 20 ou superior (validado com Node 24).
- Projeto Supabase e uma conexão **Session Pooler** na porta 5432 para execução persistente local.
- Copie `.env.example` para `.env` e substitua somente no arquivo local os valores de exemplo.

```powershell
npm.cmd install
npx.cmd supabase login
npx.cmd supabase link --project-ref SEU_PROJECT_REF
npm.cmd run migrate
npm.cmd run dev
```

O servidor valida todas as variáveis antes de abrir a porta. `DATABASE_URL`, `SUPABASE_SECRET_KEY` e a senha PostgreSQL são segredos exclusivos do backend. Nunca use esses valores no navegador. `SUPABASE_PUBLISHABLE_KEY` pode ser usada em clientes públicos; os nomes legados `SUPABASE_ANON_KEY` e `SUPABASE_SERVICE_ROLE_KEY` continuam aceitos. `ALLOWED_ORIGINS` aceita uma lista separada por vírgulas.

## Banco e migration

`npm run migrate` usa a CLI oficial, aplica em ordem os arquivos de `supabase/migrations` no projeto vinculado e registra cada versão em `supabase_migrations.schema_migrations`. Confirme o alvo com `npm run migrate:status` antes de qualquer push. A migration inicial cria todas as tabelas, constraints, índices, trigger de perfil, políticas RLS e buckets. Antes de aplicar em um banco com dados, faça backup e revise o dry-run; as migrations não desfazem nem apagam tabelas existentes.

Tabelas: `profiles`, `access_requests`, `companies`, `jobs`, `applications`, `application_status_history`, `saved_jobs`, `services`, `service_media`, `service_requests`, `reviews`, `skills`, `profile_skills`, `portfolio_items`, `conversations`, `conversation_participants`, `messages`, `notifications`, `user_preferences` e `audit_logs`.

O papel global é `usuario` ou `administrador`. Candidato é a capacidade padrão de qualquer usuário. Publicar vaga e serviço são permissões independentes, solicitadas em `access_requests` e aprovadas pelo administrador. As decisões e moderações relevantes geram auditoria.

## Storage

| Bucket | Visibilidade | Tipos |
|---|---|---|
| `avatars`, `covers`, `portfolio`, `service-media` | público | JPEG, PNG, WebP |
| `resumes` | privado | PDF, DOC, DOCX |

Os objetos usam nomes aleatórios sob a pasta UUID do proprietário. Currículos nunca recebem URL pública; `/api/applications/:id/resume-url` verifica candidato, autor da vaga ou administrador e gera URL assinada curta.

## API e autenticação

Abra `http://localhost:3000/api/docs`. Envie o access token do login como:

```http
Authorization: Bearer SEU_ACCESS_TOKEN
```

Exemplos:

```http
POST /api/access-requests
Content-Type: application/json
Authorization: Bearer TOKEN

{"permission":"publicar_vaga","justification":"Sou responsável pelo recrutamento da empresa."}
```

```http
GET /api/jobs?q=desenvolvedor&state=SP&page=1&limit=20
```

```http
POST /api/jobs/UUID_DA_VAGA/applications
Authorization: Bearer TOKEN
Content-Type: multipart/form-data

file=@curriculo.pdf
cover_message=Tenho experiência compatível.
```

Respostas de sucesso usam `{ "success": true, "data": ..., "message": "..." }`; erros usam `{ "success": false, "error": { "code": "...", "message": "...", "details": [] } }`.

## Segurança

- Bearer token validado por `auth.getUser`, seguido da leitura do perfil e bloqueio de contas suspensas.
- RLS em todas as tabelas públicas, com propriedade/participação e políticas de leitura necessárias a `UPDATE`.
- Autorização repetida no backend, SQL parametrizado, Helmet, CORS restrito, limite de JSON, rate limits e logger com tokens/senhas redigidos.
- `service_role` fica apenas no processo do backend. Dados de autorização não usam `user_metadata`.
- Exclusão de empresas, vagas e serviços é lógica; relacionamentos históricos são preservados.

## Testes e qualidade

```powershell
npm.cmd run lint
npm.cmd test
```

Os testes HTTP isolam Supabase, e-mail, Storage e banco por doubles injetados. Para um teste integrado real, crie um projeto Supabase separado, preencha `.env`, aplique a migration e execute manualmente a coleção `postman/LG_Vagas.postman_collection.json`. Nunca use o banco de produção em testes destrutivos.

## Etapas no painel Supabase

1. Em **Connect**, copie a URL do Session Pooler e monte `DATABASE_URL` com SSL.
2. Em **Project Settings > API**, copie URL, chave publicável/anon e service role para o `.env` local.
3. Configure em **Authentication > URL Configuration** o endereço de redefinição usado em `PASSWORD_RESET_REDIRECT_URL`.
4. Configure SMTP para envio real de confirmação/recuperação.
5. Execute `npm run migrate`; ela cria/atualiza os buckets e políticas.
6. Crie o primeiro usuário normalmente e, no SQL Editor, promova-o uma única vez: `update public.profiles set role='administrador' where id='UUID';`.
7. Confira os Security/Performance Advisors antes de produção.

## Observações operacionais

O health check retorna 503 sem detalhes internos quando o banco está indisponível. O pool aceita no máximo `DATABASE_POOL_MAX` conexões e pode futuramente usar Transaction Pooler apenas trocando `DATABASE_URL`. Para produção, configure chaves por secret manager, restrinja origens e mantenha backups/PITR conforme o plano do projeto.
