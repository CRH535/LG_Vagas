-- Scoped backup of the three EMPTY legacy tables in LG_Vagas.
-- Source: live PostgreSQL catalog; no Auth credentials or application records.
-- Captured after exact COUNT(*)=0 on each target. Restore ONLY into absent tables.
begin;
create table public."usuarios" (
  "id" bigint generated always as identity (sequence name public."usuarios_id_seq" start with 1 increment by 1 minvalue 1 maxvalue 9223372036854775807 cache 1 no cycle) not null,
  "usuario" character varying(50) not null,
  "senha_hash" character varying(255) not null,
  "empregador" boolean default false not null
);
alter table public."usuarios" owner to postgres;
create table public."informacoes_usuarios" (
  "id" bigint generated always as identity (sequence name public."informacoes_usuarios_id_seq" start with 1 increment by 1 minvalue 1 maxvalue 9223372036854775807 cache 1 no cycle) not null,
  "usuario_id" bigint not null,
  "nome_completo" character varying(75),
  "email" character varying(75),
  "telefone" character varying(20),
  "data_criacao" timestamp without time zone default CURRENT_TIMESTAMP not null,
  "experiencias_profissionais" jsonb default '[]'::jsonb,
  "formacoes_academicas" jsonb default '[]'::jsonb,
  "competencias" jsonb default '[]'::jsonb,
  "certificacoes" jsonb default '[]'::jsonb,
  "projetos" jsonb default '[]'::jsonb
);
alter table public."informacoes_usuarios" owner to postgres;
create table public."vagas" (
  "id" bigint generated always as identity (sequence name public."vagas_id_seq" start with 1 increment by 1 minvalue 1 maxvalue 9223372036854775807 cache 1 no cycle) not null,
  "empregador_id" bigint not null,
  "titulo" character varying(150) not null,
  "descricao" text not null,
  "empresa" character varying(150) not null,
  "localizacao" character varying(150),
  "tipo_trabalho" character varying(30) default 'presencial'::character varying not null,
  "tipo_contrato" character varying(50),
  "nivel_experiencia" character varying(50),
  "salario_minimo" numeric(10,2),
  "salario_maximo" numeric(10,2),
  "requisitos" text,
  "beneficios" text,
  "quantidade_vagas" integer default 1 not null,
  "data_publicacao" timestamp without time zone default CURRENT_TIMESTAMP not null,
  "data_expiracao" timestamp without time zone,
  "status" character varying(20) default 'publicada'::character varying not null
);
alter table public."vagas" owner to postgres;
alter table public."informacoes_usuarios" add constraint "informacoes_usuarios_email_key" UNIQUE (email);
alter table public."informacoes_usuarios" add constraint "informacoes_usuarios_pkey" PRIMARY KEY (id);
alter table public."informacoes_usuarios" add constraint "informacoes_usuarios_usuario_id_key" UNIQUE (usuario_id);
alter table public."usuarios" add constraint "usuarios_pkey" PRIMARY KEY (id);
alter table public."usuarios" add constraint "usuarios_usuario_key" UNIQUE (usuario);
alter table public."vagas" add constraint "chk_quantidade_vagas" CHECK ((quantidade_vagas > 0));
alter table public."vagas" add constraint "chk_salario" CHECK (((salario_minimo IS NULL) OR (salario_maximo IS NULL) OR (salario_minimo <= salario_maximo)));
alter table public."vagas" add constraint "chk_status_vaga" CHECK (((status)::text = ANY ((ARRAY['rascunho'::character varying, 'publicada'::character varying, 'encerrada'::character varying, 'cancelada'::character varying])::text[])));
alter table public."vagas" add constraint "chk_tipo_trabalho" CHECK (((tipo_trabalho)::text = ANY ((ARRAY['presencial'::character varying, 'remoto'::character varying, 'hibrido'::character varying])::text[])));
alter table public."vagas" add constraint "vagas_pkey" PRIMARY KEY (id);
alter table public."informacoes_usuarios" add constraint "fk_informacoes_usuario" FOREIGN KEY (usuario_id) REFERENCES usuarios(id) ON DELETE CASCADE;
alter table public."vagas" add constraint "fk_vaga_empregador" FOREIGN KEY (empregador_id) REFERENCES usuarios(id) ON DELETE CASCADE;
CREATE INDEX vagas_empregador_id_idx ON public.vagas USING btree (empregador_id);
alter table public."usuarios" enable row level security;
revoke all privileges on table public."usuarios" from public,anon,authenticated;
grant all privileges on table public."usuarios" to service_role;
comment on table public."usuarios" is 'LEGACY: tabela do protótipo anterior; não usar em novas integrações.';
create policy "legacy_deny_all" on public."usuarios" as RESTRICTIVE for ALL to "anon","authenticated" using (false) with check (false);
select pg_catalog.setval('public.usuarios_id_seq',1,false);
alter table public."informacoes_usuarios" enable row level security;
revoke all privileges on table public."informacoes_usuarios" from public,anon,authenticated;
grant all privileges on table public."informacoes_usuarios" to service_role;
comment on table public."informacoes_usuarios" is 'LEGACY: tabela do protótipo anterior; não usar em novas integrações.';
create policy "legacy_deny_all" on public."informacoes_usuarios" as RESTRICTIVE for ALL to "anon","authenticated" using (false) with check (false);
select pg_catalog.setval('public.informacoes_usuarios_id_seq',1,false);
alter table public."vagas" enable row level security;
revoke all privileges on table public."vagas" from public,anon,authenticated;
grant all privileges on table public."vagas" to service_role;
comment on table public."vagas" is 'LEGACY: tabela do protótipo anterior; use public.jobs no backend atual.';
create policy "legacy_deny_all" on public."vagas" as RESTRICTIVE for ALL to "anon","authenticated" using (false) with check (false);
select pg_catalog.setval('public.vagas_id_seq',1,false);
grant all privileges on sequence public.usuarios_id_seq,public.informacoes_usuarios_id_seq,public.vagas_id_seq to anon,authenticated,service_role;
commit;
