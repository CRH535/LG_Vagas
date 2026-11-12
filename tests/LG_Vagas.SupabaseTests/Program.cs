using System.Text.Json;
using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.Extensions.Configuration;
using LG_Vagas.Services;

if (args.Contains("--lifecycle"))
{
    await AccountLifecycleTests.RunAsync();
    return;
}

if (args.Contains("--mapping"))
{
    await SchemaMappingAudit.RunAsync();
    return;
}

if (args.Contains("--http") || args.Contains("--ui-server"))
{
    await HttpLoginTests.RunAsync(args.Contains("--ui-server"));
    return;
}

if (args.Contains("--auth"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("LG_Vagas-Unificacao-LinkedIn-Local").Build();
    using var http = new HttpClient { BaseAddress = new Uri(config["Supabase:Url"]!.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(15) };
    http.DefaultRequestHeaders.Add("apikey", config["Supabase:PublishableKey"]!);
    var auth = new SupabaseAuth(http);
    var session = await auth.LoginAsync(config["IntegrationTest:Email"]!, config["IntegrationTest:Password"]!, default);
    var refreshed = await auth.RefreshAsync(session.RefreshToken!, default);
    var user = await auth.UserAsync(refreshed.AccessToken!, default);
    var id = user.GetProperty("id").GetString()!;
    if (await auth.PrincipalAsync(user, refreshed.AccessToken!, default) is null) throw new Exception("Refresh did not yield an active principal.");
    Console.WriteLine("PASS: real Supabase password login and refresh token grant");
    await auth.LogoutAsync(refreshed.AccessToken!, default);
    if (await auth.ProfileAsync(id, refreshed.AccessToken!, default) is not null) throw new Exception("Revoked session retained RLS access.");
    Console.WriteLine("PASS: real logout revokes session and RLS rejects the remaining access token");
    return;
}

if (args.Contains("--probe"))
{
    var config = new ConfigurationBuilder().AddUserSecrets("LG_Vagas-Unificacao-LinkedIn-Local").Build();
    var raw = config.GetConnectionString("SupabasePostgres")!;
    var settings = new NpgsqlConnectionStringBuilder(raw) { Timeout = 8, SslMode = SslMode.VerifyFull };
    await using var probe = new NpgsqlConnection(settings.ConnectionString);
    await probe.OpenAsync();
    await using var command = new NpgsqlCommand("select rolsuper or rolbypassrls or rolinherit from pg_roles where rolname=current_user", probe);
    if (await command.ExecuteScalarAsync() is not false) throw new Exception("Backend role is not restricted.");
    Console.WriteLine("PASS: configured Supabase pooler accepts VerifyFull TLS and restricted runtime credentials");
    return;
}

var connectionString = Environment.GetEnvironmentVariable("LGVAGAS_TEST_POSTGRES")
    ?? "Host=127.0.0.1;Port=55439;Database=postgres;Username=postgres;SSL Mode=Disable";
var parsed = new NpgsqlConnectionStringBuilder(connectionString);
if (parsed.Host is not ("127.0.0.1" or "localhost")) throw new InvalidOperationException("Tests require an isolated loopback PostgreSQL database.");
await using var connection = new NpgsqlConnection(connectionString);
await connection.OpenAsync();
await using var transaction = await connection.BeginTransactionAsync();
var checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); checks++; Console.WriteLine("PASS: " + name); }
async Task<int> Sql(string sql, params NpgsqlParameter[] parameters)
{
    await using var command = new NpgsqlCommand(sql, connection, transaction);
    command.Parameters.AddRange(parameters);
    return await command.ExecuteNonQueryAsync();
}
async Task<T?> Scalar<T>(string sql)
{
    await using var command = new NpgsqlCommand(sql, connection, transaction);
    var value = await command.ExecuteScalarAsync();
    return value is null or DBNull ? default : (T)value;
}
var admin = Guid.NewGuid(); var employer = Guid.NewGuid(); var candidate = Guid.NewGuid(); var stranger = Guid.NewGuid();
var sessions = new Dictionary<Guid, Guid>();
foreach (var (id, name) in new[] { (admin, "Admin Test"), (employer, "Employer Test"), (candidate, "Candidate Test"), (stranger, "Stranger Test") })
{
    var sid = Guid.NewGuid(); sessions[id] = sid;
    await Sql("insert into auth.users(id,email,raw_user_meta_data) values(@id,@email,@metadata::jsonb); insert into auth.sessions(id,user_id) values(@sid,@id)",
        new("id", id), new("email", id + "@example.invalid"), new("metadata", JsonSerializer.Serialize(new { full_name = name })), new("sid", sid));
}
await Sql($"update public.profiles set role='administrador' where id='{admin}'");
async Task As(Guid? id)
{
    await Sql("RESET ROLE");
    var claims = id is null ? "{}" : JsonSerializer.Serialize(new { sub = id.ToString(), session_id = sessions[id.Value].ToString(), role = "authenticated" });
    await Sql("select set_config('request.jwt.claims',@claims,true)", new NpgsqlParameter("claims", claims));
    await Sql(id is null ? "SET LOCAL ROLE anon" : "SET LOCAL ROLE authenticated");
}
async Task Denied(string sql, string name, params string[] states)
{
    await transaction.SaveAsync("denied");
    try { await Sql(sql); throw new Exception("FAIL allowed: " + name); }
    catch (PostgresException e) when (states.Contains(e.SqlState))
    { await transaction.RollbackAsync("denied"); Check(true, name); }
}
PortalDbContext Db()
{
    var db = new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>().UseNpgsql(connection).Options);
    db.Database.UseTransaction(transaction);
    return db;
}

await As(candidate);
await using (var db = Db())
{
    var profile = await db.Perfis.SingleAsync(x => x.UsuarioId == candidate.ToString());
    Check(!profile.Publico, "new profile defaults to private");
    profile.Experiencias = "Desenvolvedor\nTrabalho com C#";
    profile.Formacao = "Sistemas de Informação"; profile.Competencias = "C#\nSQL";
    profile.Certificacoes = "Certificação de teste"; profile.Projetos = "LG Vagas";
    await db.SaveChangesAsync();
}
await using (var db = Db())
{
    var p = await db.Perfis.SingleAsync(x => x.UsuarioId == candidate.ToString());
    Check(p.Experiencias == "Desenvolvedor\nTrabalho com C#" && p.Certificacoes == "Certificação de teste", "professional JSONB round trip in fresh EF context");
}
Check(await Scalar<string>($"select jsonb_typeof(experiences) from public.profiles where id='{candidate}'") == "array", "PostgreSQL stores arrays as JSONB");
await Denied($"update public.profiles set experiences='{{}}' where id='{candidate}'", "reject invalid JSONB shape", "23514");
await Denied($"update public.profiles set competencies='[{{\"role\":\"admin\"}}]' where id='{candidate}'", "reject non-string JSON entries", "23514");
await Denied($"update public.profiles set role='administrador' where id='{candidate}'", "cannot grant own administrator role", "42501");
await Denied($"update public.profiles set account_status='blocked' where id='{candidate}'", "cannot change protected account status", "42501");
Check(await Sql($"update public.profiles set bio='intrusion' where id='{employer}'") == 0, "cannot update another private profile");
await Denied("select phone from public.profiles", "private phone not exposed through column grants", "42501");
await Denied($"insert into public.access_requests(user_id,permission,justification) values('{employer}','publicar_vaga','imposter')", "cannot request permission for someone else", "42501");
await Denied($"insert into public.access_requests(user_id,permission,status,justification) values('{candidate}','publicar_vaga','aprovada','intrusion')", "cannot approve own employer access", "42501");
if (await Scalar<bool>("select to_regclass('public.usuarios') is null"))
    Check(true, "retired legacy credentials table is absent");
else
    await Denied("select * from public.usuarios", "legacy credentials are inaccessible", "42501");
var candidateCompany = Guid.NewGuid();
await Sql($"insert into public.companies(id,owner_id,legal_name,trade_name) values('{candidateCompany}','{candidate}','Test','Test')");
await Denied($"insert into public.jobs(company_id,author_id,title,description,category,employment_type,work_model,status) values('{candidateCompany}','{candidate}','Forbidden','Description test','Test','CLT','remoto','published')", "candidate cannot publish jobs", "42501");

await As(employer);
Guid permission;
await using (var db = Db())
{
    var p = new PermissaoPublicacao { UsuarioId = employer.ToString(), Tipo = "Vaga", Justificativa = "Test employer permission request" };
    db.Permissoes.Add(p); await db.SaveChangesAsync(); permission = p.Id;
}
Check(await Sql($"update public.access_requests set status='aprovada' where id='{permission}'") == 0, "pending employer cannot approve request");
await As(admin);
await using (var db = Db())
{
    var p = await db.Permissoes.SingleAsync(x => x.Id == permission); p.Status = "Aprovada";
    p.AvaliadorId = admin.ToString(); p.AvaliadaEmUtc = DateTime.UtcNow; await db.SaveChangesAsync();
    Check(await db.Permissoes.AnyAsync(x => x.Id == permission && x.Status == "Aprovada"), "administrator approves employer request");
}
await As(employer);
Guid job;
await using (var db = Db())
{
    var company = new Empresa { Nome = "Empresa Teste", NomeFantasia = "Empresa Teste", ProprietarioId = employer.ToString() };
    db.Empresas.Add(company);
    var v = new Vaga { EmpresaId = company.Id, Empresa = company.Nome, AutorId = employer.ToString(), Titulo = "Vaga de integração", Cidade = "Cidade Teste", Descricao = "Vaga usada para testar a integração PostgreSQL.", Requisitos = "C#\nSQL" };
    db.Vagas.Add(v); await db.SaveChangesAsync(); job = v.Id;
}
await using (var db = Db())
{
    var v = await db.Vagas.SingleAsync(x => x.Id == job);
    Check(v.Empresa == "Empresa Teste" && v.Requisitos == "C#\nSQL" && v.Status == "published", "employer job and company persist in real PostgreSQL");
    v.Descricao = "Descrição alterada pelo próprio empregador."; await db.SaveChangesAsync();
}
await As(stranger);
Check(await Sql($"update public.jobs set title='intrusion' where id='{job}'") == 0, "another employer cannot edit job");
await Denied($"insert into public.resumes(user_id,content) values('{candidate}',decode('255044462d312e37','hex'))", "cannot upload another user's resume", "42501");
await As(candidate);
Guid application;
await using (var db = Db())
{
    var a = new Candidatura { VagaId = job, CandidatoId = candidate.ToString(), Mensagem = null };
    db.Candidaturas.Add(a); await db.SaveChangesAsync(); application = a.Id;
    db.VagasSalvas.Add(new VagaSalva { VagaId = job, UsuarioId = candidate.ToString() });
    db.Curriculos.Add(new CurriculoProfissional { UsuarioId = candidate.ToString(), Conteudo = "%PDF-1.7 test"u8.ToArray() });
    await db.SaveChangesAsync();
}
await Denied($"insert into public.applications(job_id,candidate_id) values('{job}','{candidate}')", "unique constraint prevents duplicate applications", "23505");
await Denied($"update public.applications set status='approved' where id='{application}'", "candidate cannot approve own application", "42501", "23514");
await using (var db = Db())
{
    Check(await db.Candidaturas.Include(x => x.Vaga).AnyAsync(x => x.Id == application && x.Vaga.Id == job), "candidate reads application history and job");
    Check((await db.Curriculos.SingleAsync()).Conteudo.SequenceEqual("%PDF-1.7 test"u8.ToArray()), "private PDF round trip");
    Check(await db.VagasSalvas.Include(x => x.Vaga).CountAsync() == 1, "saved job composite key round trip");
}
await using (var db = Db()) Check((await db.Candidaturas.SingleAsync(x => x.Id == application)).Mensagem is null, "nullable cover message round trip");
await As(stranger);
Check(await Scalar<long>("select count(*) from public.applications") == 0, "unrelated user cannot read applications");
Check(await Scalar<long>("select count(*) from public.resumes") == 0, "unrelated user cannot read private PDFs");
await As(employer);
await using (var db = Db())
{
    var a = await db.Candidaturas.SingleAsync(x => x.Id == application);
    a.Status = "Em análise"; await db.SaveChangesAsync(); a.Status = "Aprovada"; await db.SaveChangesAsync();
    Check(await db.Candidaturas.AnyAsync(x => x.Id == application && x.Status == "Aprovada"), "employer controls received application status");
}
await Denied($"update public.jobs set moderation_blocked=true where id='{job}'", "employer cannot change moderation flag", "42501");
await As(admin);
await Sql($"update public.jobs set moderation_blocked=true,status='paused',deleted_at=now() where id='{job}'");
await As(candidate);
await using (var db = Db()) Check(await db.Candidaturas.IgnoreQueryFilters().Include(x => x.Vaga).AnyAsync(x => x.Id == application), "candidate history survives paused and removed job");
await As(stranger);
Check(await Scalar<long>($"select count(*) from public.jobs where id='{job}'") == 0, "unrelated user cannot read paused job");
await As(employer);
await Denied($"update public.jobs set status='published' where id='{job}'", "moderation block cannot be bypassed by owner", "42501");
await As(admin);
await Sql($"update public.jobs set moderation_blocked=false,status='published',deleted_at=null where id='{job}'");

// Services and their recipient check use the same real RLS as the Data API.
await Sql($"insert into public.access_requests(user_id,permission,justification) values('{admin}','publicar_servico','Admin service test')");
Guid service;
await using (var db = Db())
{
    var s = new Servico { AutorId = admin.ToString(), Profissional = "Admin Test", Titulo = "Serviço de teste", Cidade = "Cidade", Categoria = "TI", Descricao = "Descrição do serviço de teste para persistência." };
    db.Servicos.Add(s); await db.SaveChangesAsync(); service = s.Id;
}
await As(candidate);
await Denied($"insert into public.service_requests(service_id,client_id,provider_id,need_description) values('{service}','{candidate}','{employer}','Invalid recipient')", "cannot redirect service request to another provider", "42501");
Guid request;
await using (var db = Db())
{
    var s = new SolicitacaoServico { ServicoId = service, SolicitanteId = candidate.ToString(), PrestadorId = admin.ToString(), Mensagem = "Mensagem da solicitação de serviço" };
    db.SolicitacoesServicos.Add(s); await db.SaveChangesAsync(); request = s.Id;
}
await As(admin);
await using (var db = Db())
{
    var s = await db.SolicitacoesServicos.SingleAsync(x => x.Id == request);
    s.Status = "Em atendimento"; await db.SaveChangesAsync(); s.Status = "Concluída"; await db.SaveChangesAsync();
    Check(s.Status == "Concluída", "provider can receive and complete service request");
}
await Sql($"update public.services set status='paused',deleted_at=now() where id='{service}'");
await As(candidate);
await using (var db = Db()) Check(await db.SolicitacoesServicos.IgnoreQueryFilters().Include(x => x.Servico).AnyAsync(x => x.Id == request), "client history survives paused and removed service");
await As(admin);
await Sql($"update public.services set status='published',deleted_at=null where id='{service}'");
await As(null);
await using (var db = Db())
{
    Check(await db.Vagas.AnyAsync(x => x.Id == job) && await db.Servicos.AnyAsync(x => x.Id == service), "anonymous reads published jobs and services");
    Check(await db.Perfis.CountAsync() == 0, "anonymous cannot read private profiles");
}
await Denied("select * from public.applications", "anonymous cannot read applications", "42501");
await As(candidate);
await using (var db = Db())
{
    var p = await db.Perfis.SingleAsync(x => x.UsuarioId == candidate.ToString()); p.Publico = true; await db.SaveChangesAsync();
}
await As(null);
await using (var db = Db()) Check((await db.Perfis.SingleAsync()).NomeCompleto == "Candidate Test", "explicitly published portfolio is public");
await As(employer);
foreach (var status in new[] { "draft", "closed", "cancelled" })
{
    var statusJob = Guid.NewGuid();
    await Sql($"insert into public.jobs(id,company_id,author_id,title,description,category,employment_type,work_model,status,city) select '{statusJob}',company_id,author_id,'Status regression','Status preservation regression','TI','CLT','remoto','{(status == "draft" ? "draft" : "published")}',null from public.jobs where id='{job}'");
    if (status != "draft") await Sql($"update public.jobs set status='{status}' where id='{statusJob}'");
    await using (var db = Db())
    {
        var record = await db.Vagas.SingleAsync(x => x.Id == statusJob);
        Check(record.Status == status && !record.Ativa && record.Cidade is null, "reads exact job status and nullable city: " + status);
        record.Descricao = "Unrelated description edit preserves lifecycle status.";
        await db.SaveChangesAsync();
    }
    Check(await Scalar<string>($"select status from public.jobs where id='{statusJob}'") == status, "unrelated edit preserves job status: " + status);
}
await As(admin);
await Sql($"update public.services set status='closed',city=null where id='{service}'");
await using (var db = Db())
{
    var record = await db.Servicos.SingleAsync(x => x.Id == service);
    Check(record.Status == "closed" && !record.Ativo && record.Cidade is null, "closed service and nullable city remain distinct");
    record.Descricao = "Unrelated service description edit preserves closed state.";
    await db.SaveChangesAsync();
}
Check(await Scalar<string>($"select status from public.services where id='{service}'") == "closed", "unrelated edit preserves service closed status");
await Sql($"update public.profiles set account_status='blocked' where id='{stranger}'");
await As(stranger);
Check(await Scalar<long>("select count(*) from public.jobs") == 0, "blocked account loses authenticated data access");
await As(admin);
await Sql($"update public.access_requests set status='revogada' where id='{permission}'");
await As(employer);
await Denied($"update public.jobs set description='Still publishing' where id='{job}'", "revoked employer cannot maintain a published job", "42501");
await As(candidate);
await Sql("RESET ROLE");
await Sql($"delete from auth.sessions where id='{sessions[candidate]}'");
await As(candidate);
Check(await Scalar<long>("select count(*) from public.resumes") == 0, "revoked session blocks even unexpired JWT context");
await transaction.RollbackAsync();
Console.WriteLine($"SUCCESS: {checks} PostgreSQL/EF/RLS checks; all fixture data rolled back.");
