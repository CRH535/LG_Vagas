// Loopback-only cleanup rehearsal. No remote connection or filesystem deletion.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { spawnSync } = require('child_process');
const root = path.resolve(__dirname, '../..');
process.chdir(root);
const output = path.join(root, 'output/cleanup-audit');
fs.mkdirSync(output, { recursive: true });
const backup = fs.readFileSync(path.join(output, 'backup-path.txt'), 'utf8').replace(/^\uFEFF/, '').trim();
const manifest = JSON.parse(fs.readFileSync(path.join(backup, 'manifest.json'), 'utf8').replace(/^\uFEFF/, ''));
const source = JSON.parse(fs.readFileSync(path.join(backup, 'catalog.json'), 'utf8'));
const names = ['usuarios', 'informacoes_usuarios', 'vagas'];
const cleanupName = fs.readdirSync('supabase/migrations').find(name => name.endsWith('_remove_empty_legacy_tables.sql'));
const cleanupFile = cleanupName ? path.join('supabase/migrations', cleanupName)
  : 'supabase/proposals/20261112021219_remove_empty_legacy_tables.sql';
const list = names.map(name => "'" + name + "'").join(',');
const database = 'lgvagas_cleanup_' + crypto.randomUUID().replaceAll('-', '');
if (!/^lgvagas_cleanup_[a-f0-9]{32}$/.test(database) || source.project !== 'xvkowermbihkqslcgwzo') throw new Error('Unexpected fixture scope');
const connection = ['-X', '-q', '-v', 'ON_ERROR_STOP=1', '-h', '127.0.0.1', '-p', '55439', '-U', 'postgres'];
function run(executable, args, log, env = process.env, expectedFailure = false) {
  const result = spawnSync(executable, args, { encoding: 'utf8', cwd: root, env, maxBuffer: 8 * 1024 * 1024 });
  if (log) fs.writeFileSync(path.join(output, log), (result.stdout || '') + (result.stderr || ''));
  if (result.error || (expectedFailure ? result.status === 0 : result.status !== 0))
    throw new Error(log ? 'Command did not meet expectation; inspect ' + log : (result.stderr || result.error?.message));
  return result.stdout.trim();
}
const sql = (query, db = database) => run('psql.exe', [...connection, '-A', '-t', '-d', db, '-c', query]);
const file = (filename, log, fail = false) => run('psql.exe', [...connection, '-d', database, '-f', filename], log, process.env, fail);
const checks = [];
function check(ok, label) { if (!ok) throw new Error('FAIL: ' + label); checks.push(label); console.log('PASS cleanup: ' + label); }
function stable(value) {
  if (Array.isArray(value)) return value.map(stable);
  if (value && typeof value === 'object') return Object.fromEntries(Object.keys(value).sort().map(key => [key, stable(value[key])]));
  return value;
}
function equal(actual, expected) { return JSON.stringify(stable(actual)) === JSON.stringify(stable(expected)); }
const legacyCatalog = `select jsonb_build_object(
 'columns',(select jsonb_agg(to_jsonb(t) order by table_name,column_name) from
  (select n.nspname as schema,c.relname as table_name,a.attname as column_name,format_type(a.atttypid,a.atttypmod) as type,
    a.attnotnull as required,pg_get_expr(d.adbin,d.adrelid) as default_value,a.attidentity,a.attgenerated,pg_get_userbyid(c.relowner) as owner
   from pg_class c join pg_namespace n on n.oid=c.relnamespace join pg_attribute a on a.attrelid=c.oid
   left join pg_attrdef d on d.adrelid=c.oid and d.adnum=a.attnum where n.nspname='public' and c.relname in(${list}) and a.attnum>0 and not a.attisdropped) t),
 'constraints',(select jsonb_agg(to_jsonb(t) order by table_name,conname) from
  (select n.nspname as schema,c.relname as table_name,k.conname,k.contype,pg_get_constraintdef(k.oid) as definition from pg_constraint k join pg_class c on c.oid=k.conrelid join pg_namespace n on n.oid=c.relnamespace where n.nspname='public' and c.relname in(${list})) t),
 'indexes',(select jsonb_agg(to_jsonb(i) order by tablename,indexname) from pg_indexes i where schemaname='public' and tablename in(${list})),
 'policies',(select jsonb_agg(to_jsonb(p) order by tablename,policyname) from pg_policies p where schemaname='public' and tablename in(${list})),
 'acls',(select jsonb_agg(jsonb_build_object('table',c.relname,'acl',c.relacl::text,'owner',pg_get_userbyid(c.relowner),'force_rls',c.relforcerowsecurity) order by c.relname) from pg_class c join pg_namespace n on n.oid=c.relnamespace where n.nspname='public' and c.relname in(${list})),
 'sequence_acls',(select jsonb_agg(jsonb_build_object('name',c.relname,'acl',c.relacl::text) order by c.relname) from pg_class c join pg_namespace n on n.oid=c.relnamespace where n.nspname='public' and c.relname in('usuarios_id_seq','informacoes_usuarios_id_seq','vagas_id_seq')),
 'tables',(select jsonb_agg(jsonb_build_object('schema',n.nspname,'name',c.relname,'relkind',c.relkind,'rls',c.relrowsecurity,'comment',obj_description(c.oid,'pg_class')) order by c.relname) from pg_class c join pg_namespace n on n.oid=c.relnamespace where n.nspname='public' and c.relname in(${list})))`;
const sort = (array, key) => [...array].sort((a,b) => key(a).localeCompare(key(b), 'en'));
function verifyRestore(label) {
  const actual = JSON.parse(sql(legacyCatalog));
  // PostgreSQL 18 catalogs NOT NULL separately and rewrites varchar-array casts.
  // Nullability is compared in columns; compare enum checks by column and values.
  actual.constraints = actual.constraints.filter(c => c.contype !== 'n');
  actual.indexes = actual.indexes.map(({ schemaname,tablename,indexname,indexdef }) => ({ schemaname,tablename,indexname,indexdef }));
  const expected = {
    columns: sort(source.columns.filter(c => c.schema === 'public' && names.includes(c.table_name)), x => x.table_name + '.' + x.column_name),
    constraints: sort(source.constraints.filter(c => names.includes(c.table_name)).map(c => ({ ...c })), x => x.table_name + '.' + x.conname),
    indexes: sort(source.indexes.filter(c => names.includes(c.tablename)), x => x.tablename + '.' + x.indexname),
    policies: sort(source.logic.policies.filter(c => c.schemaname === 'public' && names.includes(c.tablename)), x => x.tablename + '.' + x.policyname),
    acls: sort(source.legacy_acls, x => x.table), sequence_acls: sort(source.legacy_sequence_acls, x => x.name),
    tables: sort(source.tables.filter(c => c.schema === 'public' && names.includes(c.name)).map(({ schema,name,relkind,rls,comment }) => ({ schema,name,relkind,rls,comment })), x => x.name)
  };
  for (const collection of [actual.constraints, expected.constraints])
    for (const constraint of collection)
      if (['chk_status_vaga','chk_tipo_trabalho'].includes(constraint.conname)) {
        if (!constraint.definition.includes(' = ANY ')) throw new Error('Unexpected enum check shape');
        constraint.definition = JSON.stringify({ column: constraint.conname === 'chk_status_vaga' ? 'status' : 'tipo_trabalho',
          values: [...constraint.definition.matchAll(/'([^']+)'/g)].map(match => match[1]) });
      }
  // Database collation ordering is not part of the schema equivalence assertion.
  for (const key of Object.keys(expected)) actual[key] = sort(actual[key], x => JSON.stringify(stable(x)));
  for (const key of Object.keys(expected)) expected[key] = sort(expected[key], x => JSON.stringify(stable(x)));
  fs.writeFileSync(path.join(output, 'restore-comparison.json'), JSON.stringify({ actual, expected }, null, 2));
  check(equal(actual, expected), label);
}
const remainingFingerprint = `select jsonb_build_object(
 'relations',(select jsonb_agg(jsonb_build_array(n.nspname,c.relname,c.relkind,c.relrowsecurity,c.relacl::text) order by n.nspname,c.relname) from pg_class c join pg_namespace n on n.oid=c.relnamespace where n.nspname in('public','private') and c.relkind in('r','v','m') and c.relname not in(${list})),
 'constraints',(select jsonb_agg(jsonb_build_array(n.nspname,c.relname,k.conname,pg_get_constraintdef(k.oid)) order by n.nspname,c.relname,k.conname) from pg_constraint k join pg_class c on c.oid=k.conrelid join pg_namespace n on n.oid=c.relnamespace where n.nspname in('public','private') and c.relname not in(${list})),
 'policies',(select jsonb_agg(to_jsonb(p) order by schemaname,tablename,policyname) from pg_policies p where schemaname in('public','private','storage') and tablename not in(${list})),
 'functions',(select jsonb_agg(pg_get_functiondef(p.oid) order by n.nspname,p.proname,pg_get_function_identity_arguments(p.oid)) from pg_proc p join pg_namespace n on n.oid=p.pronamespace where n.nspname in('public','private') and p.prokind='f'))`;

for (const [filename, field] of [['restore_empty_legacy.sql','restore_sha256'],['catalog.json','catalog_sha256']])
  check(crypto.createHash('sha256').update(fs.readFileSync(path.join(backup, filename))).digest('hex').toUpperCase() === manifest[field], 'backup hash verified: ' + filename);
sql('create database ' + database, 'postgres');
const fixture = fs.readFileSync('tests/supabase/fixture.sql', 'utf8');
const initial = fixture.slice(0, fixture.indexOf('create table public.usuarios'));
const restore = path.join(backup, 'restore_empty_legacy.sql');
const fixturePath = path.join(output, 'local-fixture.sql');
fs.writeFileSync(fixturePath, initial);
file(fixturePath, 'fixture.log'); file(restore, 'backup-initial-restore.log');
verifyRestore('scoped remote backup restores equivalent legacy columns, constraints, indexes, policies and ACLs');
for (const name of names) sql('drop policy legacy_deny_all on public.' + name);
for (const migration of fs.readdirSync('supabase/migrations').filter(name => name.endsWith('.sql') && name !== cleanupName).sort())
  file(path.join('supabase/migrations', migration), 'migration-' + migration + '.log');
const env = { ...process.env, LGVAGAS_TEST_POSTGRES: `Host=127.0.0.1;Port=55439;Database=${database};Username=postgres;SSL Mode=Disable` };
run('dotnet', ['run','--project','tests/LG_Vagas.SupabaseTests','-c','Release'], 'baseline-tests.log', env);
const sentinel = crypto.randomUUID();
sql(`insert into auth.users(id,email,raw_user_meta_data) values('${sentinel}','${sentinel}@example.invalid','{"full_name":"Cleanup sentinel"}'); update public.profiles set projects='["Preserve marker"]' where id='${sentinel}'`);
const before = JSON.parse(sql(remainingFingerprint));
const proposal = cleanupFile;
sql("insert into public.usuarios(usuario,senha_hash) values('cleanup-local-fixture','not-a-real-credential')");
file(proposal, 'nonempty-guard.log', true);
check(names.every(name => sql("select to_regclass('public."+name+"') is not null") === 't'), 'nonempty guard aborts the whole proposal');
sql("delete from public.usuarios where usuario='cleanup-local-fixture'; select setval('public.usuarios_id_seq',1,false)");
sql('create view public.cleanup_external_dependency as select id from public.usuarios');
file(proposal, 'dependency-guard.log', true);
check(names.every(name => sql("select to_regclass('public."+name+"') is not null") === 't'), 'RESTRICT protects unexpected dependencies and rolls back prior drops');
sql('drop view public.cleanup_external_dependency');
file(proposal, 'cleanup-apply.log');
check(names.every(name => sql("select to_regclass('public."+name+"') is null") === 't'), 'only the approved-scope legacy tables are removed locally');
check(equal(JSON.parse(sql(remainingFingerprint)), before), 'remaining relations, constraints, policies and functions unchanged');
check(sql(`select projects='["Preserve marker"]'::jsonb from public.profiles where id='${sentinel}'`) === 't', 'existing modern profile and Auth linkage preserved');
for (const [mode, log] of [[null,'after-cleanup-rls.log'],['--http','after-cleanup-http.log'],['--lifecycle','after-cleanup-lifecycle.log']]) {
  const args = ['run','--project','tests/LG_Vagas.SupabaseTests','-c','Release','--no-build'];
  if (mode) args.push('--', mode);
  const result = run('dotnet', args, log, env);
  check(result.includes('SUCCESS:'), 'post-cleanup executor passed: ' + (mode || 'EF/RLS'));
}
file(restore, 'backup-rollback-restore.log');
verifyRestore('rollback from the scoped backup restores the original legacy schema and security');
check(equal(JSON.parse(sql(remainingFingerprint)), before), 'rollback leaves modern schema unchanged');
fs.writeFileSync(path.join(output, 'result.json'), JSON.stringify({ database, backup, checks, remote_changes: false }, null, 2));
console.log('SUCCESS: cleanup rehearsal, guards, post-cleanup application checks and backup recovery passed; database retained: ' + database);
