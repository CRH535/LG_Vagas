using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LG_Vagas.Data;
using LG_Vagas.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

public static class HttpLoginTests
{
    private const string Password = "LocalFixturePassword123!";

    public static async Task RunAsync(bool serve = false)
    {
        var connectionString = Environment.GetEnvironmentVariable("LGVAGAS_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Set LGVAGAS_TEST_POSTGRES to the isolated fixture database.");
        if (new NpgsqlConnectionStringBuilder(connectionString).Host is not ("127.0.0.1" or "localhost"))
            throw new InvalidOperationException("HTTP fixtures require loopback PostgreSQL.");
        var users = new[] { "candidate", "employer", "admin", "missing", "denied", "column", "inactive", "mismatch", "refresh", "registered", "limited", "pending" }
            .ToDictionary(name => name, name => new TestUser(name));
        foreach (var user in users.Values.Where(user => user.Name is not ("registered" or "limited")))
            await SeedAsync(connectionString, user);
        await ExecuteAsync(connectionString, $"update public.profiles set role='administrador' where id='{users["admin"].Id}'");
        var handler = new AuthFixtureHandler(connectionString, users);
        var queries = new QueryMeasurements();
        var deletionHandler = new DeletionFixtureHandler(connectionString, users);
        var dataDirectory = Path.Combine(Path.GetTempPath(), "lgvagas-http-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        File.WriteAllText(Path.Combine(dataDirectory, ".env"), """
            Supabase__Url=https://fixture.supabase.invalid
            Supabase__PublishableKey=sb_publishable_fixture
            ConnectionStrings__SupabasePostgres='Host=127.0.0.1;Username=lgvagas_runtime;Database=postgres'
            Integracoes__SupabaseHabilitado=true
            Integracoes__PostgresHabilitado=true
            """);
        Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_LG_VAGAS",
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../LG_Vagas/LG_Vagas")));
        using var factory = new WebApplicationFactory<SupabaseAuth>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseContentRoot(dataDirectory);
            builder.UseWebRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../LG_Vagas/LG_Vagas/wwwroot")));
            if (serve) builder.UseUrls("http://localhost:5088");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:DataDirectory"] = dataDirectory,
                ["Logging:LogLevel:Default"] = "Warning"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<PortalDbContext>>();
                services.AddDbContext<PortalDbContext>(options => options.UseNpgsql(connectionString).AddInterceptors(queries));
                services.AddHttpClient<SupabaseAuth>().ConfigurePrimaryHttpMessageHandler(() => handler);
                services.AddHttpClient<AccountLifecycleClient>().ConfigurePrimaryHttpMessageHandler(() => deletionHandler);
            });
        });
        if (serve)
        {
            factory.UseKestrel(5088);
            factory.StartServer();
            await File.WriteAllTextAsync("output/lifecycle-ui-fixture.json", JsonSerializer.Serialize(new { admin = users["admin"].Email, candidate = users["candidate"].Id }));
            Console.WriteLine("Isolated UI fixture running on http://localhost:5088");
            await Task.Delay(Timeout.Infinite);
            return;
        }
        HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("FAIL: " + message);
            checks++;
            Console.WriteLine("PASS HTTP: " + message);
        }
        async Task<HttpResponseMessage> Post(HttpClient client, string page, string action, Dictionary<string, string> fields)
        {
            var html = await client.GetStringAsync(page);
            fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(Regex.Match(html,
                "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
            return await client.PostAsync(action, new FormUrlEncodedContent(fields));
        }
        Task<HttpResponseMessage> Login(HttpClient client, string name, string password = Password)
            => Post(client, "/Account/Login", "/Account/Login", new() { ["Email"] = users[name].Email, ["Senha"] = password });
        using var candidate = Client();
        var login = await Login(candidate, "candidate");
        Check(login.StatusCode == HttpStatusCode.Redirect, "candidate without publication permission logs in");
        Check(login.Headers.Location?.OriginalString == "/Account/MinhaConta", "candidate redirect reaches account");
        Check((await candidate.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "candidate reads own private profile");
        Check((await candidate.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "page refresh preserves candidate cookie");
        var deniedJob = await Post(candidate, "/Portal/Perfil", "/Portal/PublicarVaga", new());
        Check(deniedJob.StatusCode == HttpStatusCode.Forbidden, "authenticated candidate cannot publish jobs");
        using var wrong = Client();
        var wrongLogin = await Login(wrong, "candidate", "WrongPassword");
        Check(wrongLogin.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode(await wrongLogin.Content.ReadAsStringAsync()).Contains("E-mail ou senha incorretos"), "incorrect credentials denied explicitly");
        foreach (var scenario in new[] { "missing", "denied", "column", "mismatch" })
        {
            using var client = Client();
            var response = await Login(client, scenario);
            var text = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Check(response.StatusCode == HttpStatusCode.ServiceUnavailable && text.Contains("carregar seu perfil") && !text.Contains("senha incorretos"), "profile failure classified separately: " + scenario);
            Check(!response.Headers.TryGetValues("Set-Cookie", out var values) || !values.Any(value => value.StartsWith("LGVagas.Supabase=")), "profile failure grants no session: " + scenario);
        }
        using var inactive = Client();
        Check((await Login(inactive, "inactive")).StatusCode == HttpStatusCode.Forbidden, "inactive account denied after credentials validated");
        handler.TemporaryProfileFailure = true;
        var unavailable = await candidate.GetAsync("/Portal/Perfil");
        Check(unavailable.StatusCode == HttpStatusCode.ServiceUnavailable, "temporary profile failure returns 503");
        Check(!unavailable.Headers.TryGetValues("Set-Cookie", out var expired) || !expired.Any(value => value.StartsWith("LGVagas.Supabase=;")), "temporary profile failure does not erase cookie");
        handler.TemporaryProfileFailure = false;
        Check((await candidate.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "existing session recovers after profile service recovers");
        using var refresh = Client();
        await Login(refresh, "refresh");
        handler.TemporaryProfileFailure = true;
        Check((await refresh.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.ServiceUnavailable && handler.RefreshRequests > 0, "token refresh succeeds before a temporary profile failure");
        handler.TemporaryProfileFailure = false;
        var refreshRequests = handler.RefreshRequests;
        Check((await refresh.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK && handler.RefreshRequests == refreshRequests, "renewed credentials survive a profile failure and recover without another refresh");
        using var employer = Client();
        Check((await Login(employer, "employer")).StatusCode == HttpStatusCode.Redirect, "future employer logs in before approval");
        Check((await employer.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "employer reads own private profile");
        await Post(employer, "/Portal/SolicitarPermissao?tipo=Vaga", "/Portal/SolicitarPermissao", new() { ["Tipo"] = "Vaga", ["Justificativa"] = "Teste autorizado de publicação de vagas." });
        var permission = await ScalarAsync<Guid>(connectionString, $"select id from public.access_requests where user_id='{users["employer"].Id}' and permission='publicar_vaga'");
        using var admin = Client();
        await Login(admin, "admin");
        var approved = await Post(admin, "/Admin", "/Admin/Avaliar/" + permission, new() { ["decisao"] = "Aprovada", ["observacao"] = "Teste de autorização" });
        Check(approved.StatusCode == HttpStatusCode.Redirect, "administrator approves test employer through normal endpoint");
        var published = await Post(employer, "/Portal/PublicarVaga", "/Portal/PublicarVaga", new()
        {
            ["Titulo"] = "Vaga de auditoria HTTP", ["Empresa"] = "Empresa de teste", ["Cidade"] = "Cidade de teste",
            ["Modalidade"] = "Remoto", ["TipoContrato"] = "CLT", ["Descricao"] = "Vaga criada no banco local isolado para validar publicação.", ["Requisitos"] = "C#\nPostgreSQL"
        });
        Check(published.StatusCode == HttpStatusCode.Redirect, "approved employer publishes own job through MVC/EF/RLS");
        var job = await ScalarAsync<Guid>(connectionString, $"select id from public.jobs where author_id='{users["employer"].Id}'");
        var invalidJob = new Dictionary<string, string> { ["Titulo"] = "Invalid options fixture", ["Empresa"] = "Test company", ["Cidade"] = "Test city", ["Modalidade"] = "Unknown", ["TipoContrato"] = "CLT", ["Descricao"] = "Description long enough to validate only options." };
        Check((await Post(employer, "/Portal/PublicarVaga", "/Portal/PublicarVaga", invalidJob)).StatusCode == HttpStatusCode.OK &&
            await ScalarAsync<long>(connectionString, $"select count(*) from public.jobs where author_id='{users["employer"].Id}'") == 1,
            "shared job options reject invalid publication without creating a job");
        invalidJob["Modalidade"] = "Remoto"; invalidJob["TipoContrato"] = "Unknown";
        Check((await Post(employer, "/Portal/EditarVaga/" + job, "/Portal/EditarVaga/" + job, invalidJob)).StatusCode == HttpStatusCode.OK &&
            await ScalarAsync<string>(connectionString, $"select employment_type from public.jobs where id='{job}'") == "CLT",
            "shared job options reject invalid edit without changing contract");
        var applied = await Post(candidate, "/Portal/Candidatar/" + job, "/Portal/Candidatar/" + job, new() { ["mensagem"] = "Candidatura HTTP de teste." });
        Check(applied.StatusCode == HttpStatusCode.Redirect && await ScalarAsync<long>(connectionString, $"select count(*) from public.applications where candidate_id='{users["candidate"].Id}' and job_id='{job}'") == 1, "candidate applies through normal endpoint");
        var privateWrite = await Post(candidate, "/Portal/Perfil", "/Portal/Perfil", new() { ["UsuarioId"] = users["employer"].Id.ToString(), ["Apresentacao"] = "Dados do próprio candidato", ["Experiencias"] = "Uma experiência\nOutra experiência" });
        Check(privateWrite.StatusCode == HttpStatusCode.Redirect && await ScalarAsync<string?>(connectionString, $"select bio from public.profiles where id='{users["employer"].Id}'") is null, "forged profile owner is ignored and employer data stays private");
        var forbiddenEdit = await Post(candidate, "/Portal/Perfil", "/Portal/EditarVaga/" + job, new());
        Check(forbiddenEdit.StatusCode == HttpStatusCode.Forbidden, "candidate cannot edit employer job");
        await QueryMeasurements.SeedAsync(connectionString, users["admin"].Id, users["admin"].SessionId, job);
        await ExecuteAsync(connectionString, $"update public.jobs set status='closed' where id='{job}'");
        Check((await Post(employer, "/Portal/MeusAnuncios", "/Portal/AlterarVaga/" + job, new())).StatusCode == HttpStatusCode.Conflict,
            "owner cannot reopen a permanently closed job");
        Check((await Post(admin, "/Admin/Moderacao", "/Admin/ModeracaoVaga/" + job, new())).StatusCode == HttpStatusCode.Conflict,
            "moderation cannot reopen a permanently closed job");
        using var registered = Client();
        var created = await Post(registered, "/Account/Register", "/Account/Register", new() { ["NomeCompleto"] = "Novo candidato", ["Email"] = users["registered"].Email, ["Senha"] = Password, ["ConfirmarSenha"] = Password, ["empregador"] = "true", ["role"] = "administrador" });
        Check(created.StatusCode == HttpStatusCode.Redirect && (await registered.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "new user receives own profile and authenticated session");
        Check(await ScalarAsync<string>(connectionString, $"select role from public.profiles where id='{users["registered"].Id}'") == "usuario", "registration ignores submitted employer/admin fields");
        using var limited = Client();
        var rateLimited = await Post(limited, "/Account/Register", "/Account/Register", new() { ["NomeCompleto"] = "Teste de limite", ["Email"] = users["limited"].Email, ["Senha"] = Password, ["ConfirmarSenha"] = Password });
        Check(rateLimited.StatusCode == HttpStatusCode.TooManyRequests && WebUtility.HtmlDecode(await rateLimited.Content.ReadAsStringAsync()).Contains("limite de envio"), "registration exposes actual Supabase email rate limit");
        var logout = await Post(candidate, "/Portal/Perfil", "/Account/Logout", new());
        Check(logout.StatusCode == HttpStatusCode.Redirect && (await candidate.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.Redirect, "logout removes authenticated access");
        var listing = await admin.GetStringAsync("/Admin/Usuarios");
        Check(listing.Contains("delete-account-modal") && listing.Contains("DesativarUsuario"), "administration renders account state controls and permanent deletion modal");
        using var unprivileged = Client();
        await Login(unprivileged, "candidate");
        Check((await Post(unprivileged, "/Portal/Perfil", "/Admin/ReativarUsuario/" + users["employer"].Id, new() { ["confirmacao"] = "REATIVAR" })).StatusCode == HttpStatusCode.Forbidden, "ordinary HTTP user cannot reactivate another account");
        Check((await Post(unprivileged, "/Portal/Perfil", "/Admin/ExcluirPermanentemente/" + users["employer"].Id, new() { ["confirmacao"] = "EXCLUIR" })).StatusCode == HttpStatusCode.Forbidden, "ordinary HTTP user cannot delete another account");
        Check((await admin.PostAsync("/Admin/ReativarUsuario/" + users["registered"].Id, new FormUrlEncodedContent(new Dictionary<string, string> { ["confirmacao"] = "REATIVAR" }))).StatusCode == HttpStatusCode.BadRequest, "account operations require antiforgery token");
        Check((await Post(admin, "/Admin/Usuarios", "/Admin/ExcluirPermanentemente/" + users["registered"].Id, new() { ["confirmacao"] = "excluir" })).StatusCode == HttpStatusCode.BadRequest, "permanent deletion requires exact confirmation on server");
        Check((await Post(admin, "/Admin/Usuarios", "/Admin/ExcluirPermanentemente/" + users["admin"].Id, new() { ["confirmacao"] = "EXCLUIR" })).StatusCode == HttpStatusCode.Forbidden, "administrative self deletion blocked on server");
        var failedDelete = await Post(admin, "/Admin/Usuarios", "/Admin/ExcluirPermanentemente/" + users["registered"].Id, new() { ["confirmacao"] = "EXCLUIR" });
        Check(failedDelete.StatusCode == HttpStatusCode.ServiceUnavailable && (await failedDelete.Content.ReadAsStringAsync()).Contains("não foi confirmada"), "upstream deletion failure never shows success");
        Check(await ScalarAsync<long>(connectionString, $"select count(*) from public.profiles where id='{users["registered"].Id}'") == 1, "failed HTTP deletion keeps fixture account in listing");
        Check((await Post(admin, "/Admin/Usuarios", "/Admin/DesativarUsuario/" + users["registered"].Id, new() { ["confirmacao"] = "DESATIVAR" })).StatusCode == HttpStatusCode.Redirect, "administrator deactivates fixture account through MVC");
        Check((await admin.GetStringAsync("/Admin/Usuarios?busca=registered")).Contains("ReativarUsuario"), "reloaded listing offers reactivation for deactivated account");
        Check((await registered.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.Redirect, "deactivated account loses authenticated cookie access");
        Check((await Login(registered, "registered")).StatusCode == HttpStatusCode.Forbidden, "deactivated account cannot complete login");
        Check((await Post(admin, "/Admin/Usuarios", "/Admin/ReativarUsuario/" + users["registered"].Id, new() { ["confirmacao"] = "REATIVAR" })).StatusCode == HttpStatusCode.Redirect, "administrator reactivates same fixture identity");
        Check((await Login(registered, "registered")).StatusCode == HttpStatusCode.Redirect && (await registered.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.OK, "reactivated account logs in and reads profile through MVC");
        deletionHandler.Fail = false;
        Check((await Post(admin, "/Admin/Usuarios", "/Admin/ExcluirPermanentemente/" + users["registered"].Id, new() { ["confirmacao"] = "EXCLUIR" })).StatusCode == HttpStatusCode.Redirect, "administrator permanently deletes isolated fixture account through MVC");
        Check(await ScalarAsync<long>(connectionString, $"select count(*) from auth.users where id='{users["registered"].Id}'") == 0 && !(await admin.GetStringAsync("/Admin/Usuarios?busca=registered")).Contains(users["registered"].Id.ToString()), "deleted fixture identity removed from Auth and administration listing");
        Check((await registered.GetAsync("/Portal/Perfil")).StatusCode == HttpStatusCode.Redirect, "old cookie cannot access deleted account");
        await ExecuteAsync(connectionString, "begin; select set_config('request.jwt.claims','" +
            JsonSerializer.Serialize(new { sub = users["admin"].Id, session_id = users["admin"].SessionId, role = "authenticated" }) +
            $"',true); select public.admin_begin_account_deletion('{users["pending"].Id}'); commit;");
        Check((await admin.GetStringAsync("/Admin/Usuarios?busca=pending")).Contains("Retomar exclus") &&
            !(await admin.GetStringAsync("/Admin/Usuarios?busca=pending")).Contains("ReativarUsuario"),
            "batched deletion status preserves pending-operation controls and blocks reactivation");
        var measurements = new Dictionary<string, int>();
        foreach (var (name, client, route) in new[] {
            ("AdminDashboard", admin, "/Admin"), ("AdminUsers", admin, "/Admin/Usuarios"),
            ("JobApplications", employer, "/Portal/GerenciarVaga/" + job), ("ServiceRequests", admin, "/Portal/MinhasSolicitacoes") })
        {
            queries.Reset();
            var response = await client.GetAsync(route);
            Check(response.StatusCode == HttpStatusCode.OK, "measured page renders with twenty related users: " + name);
            measurements[name] = queries.Count;
            Check(!queries.Commands.Any(sql => sql.Contains("\"experiences\"", StringComparison.Ordinal)),
                "related-user listing does not fetch professional JSONB: " + name);
        }
        handler.UserRequests = handler.ProfileRequests = 0;
        using var adminAccess = Client();
        Check((await Post(adminAccess, "/Admin/Acesso", "/Admin/Acesso", new() { ["Email"] = users["admin"].Email, ["Senha"] = Password })).StatusCode == HttpStatusCode.Redirect,
            "dedicated administrator sign-in validates protected database role");
        measurements["AdminSignInUserRequests"] = handler.UserRequests;
        measurements["AdminSignInProfileRequests"] = handler.ProfileRequests;
        Check(handler.UserRequests == 1 && handler.ProfileRequests == 1, "administrator sign-in validates identity and profile once");
        using var deniedAdmin = Client();
        var deniedAdminSignIn = await Post(deniedAdmin, "/Admin/Acesso", "/Admin/Acesso", new() { ["Email"] = users["candidate"].Email, ["Senha"] = Password });
        Check(deniedAdminSignIn.StatusCode == HttpStatusCode.OK && (await deniedAdmin.GetAsync("/Admin/Usuarios")).StatusCode == HttpStatusCode.Redirect,
            "candidate cannot gain administrative cookie through dedicated sign-in");
        foreach (var name in new[] { "AdminUsers", "JobApplications", "ServiceRequests" })
            Check(measurements[name] == 3, "related-user query count stays constant: " + name);
        Check(measurements["AdminDashboard"] == 5, "dashboard query count stays constant");
        await ExecuteAsync(connectionString, $"update public.profiles set role='usuario' where id='{users["admin"].Id}'");
        Check((await adminAccess.GetAsync("/Admin/Usuarios")).StatusCode == HttpStatusCode.Forbidden,
            "administrative role is revalidated after sign-in without stale privilege cache");
        await ExecuteAsync(connectionString, $"update public.profiles set role='administrador' where id='{users["admin"].Id}'");
        Directory.CreateDirectory("output/polimento");
        await File.WriteAllTextAsync("output/polimento/query-measurements.json", JsonSerializer.Serialize(measurements, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("QUERY MEASUREMENTS: " + JsonSerializer.Serialize(measurements));
        Console.WriteLine($"SUCCESS: {checks} HTTP checks with isolated PostgreSQL/RLS and controlled Auth transport.");
    }

    private static async Task SeedAsync(string connectionString, TestUser user)
    {
        await ExecuteAsync(connectionString, $"insert into auth.users(id,email,raw_user_meta_data) values('{user.Id}','{user.Email}','{{\"full_name\":\"{user.Name}\"}}'); insert into auth.sessions(id,user_id) values('{user.SessionId}','{user.Id}')");
    }
    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
    private static async Task<T?> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? default : (T)result;
    }
    private sealed class TestUser(string name)
    {
        public string Name { get; } = name;
        public Guid Id { get; } = Guid.NewGuid();
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Email => Id + "@example.invalid";
        public string Token => "header." + Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { sub = Id, session_id = SessionId, role = "authenticated" }))).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".signature";
    }
    private sealed class DeletionFixtureHandler(string connectionString, Dictionary<string, TestUser> users) : HttpMessageHandler
    {
        public bool Fail { get; set; } = true;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(300, cancellationToken);
            if (Fail) return new(HttpStatusCode.ServiceUnavailable) { Content = JsonContent.Create(new { code = "operation_failed" }) };
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
            var target = body.GetProperty("target").GetGuid();
            var actor = users.Values.Single(user => user.Token == request.Headers.Authorization?.Parameter);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            // Controlled Auth/Edge transport; the real database functions, purge trigger and FKs execute.
            await using var command = new NpgsqlCommand("set local role authenticated; select set_config('request.jwt.claims',@claims,true); select public.admin_begin_account_deletion(@target); reset role; delete from auth.users where id=@target", connection, transaction);
            command.Parameters.AddWithValue("claims", JsonSerializer.Serialize(new { sub = actor.Id, session_id = actor.SessionId, role = "authenticated" }));
            command.Parameters.AddWithValue("target", target);
            await command.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { deleted = true }) };
        }
    }
    private sealed class AuthFixtureHandler(string connectionString, Dictionary<string, TestUser> users) : HttpMessageHandler
    {
        public bool TemporaryProfileFailure { get; set; }
        public int UserRequests { get; set; }
        public int ProfileRequests { get; set; }
        public int RefreshRequests { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content is null ? default : await request.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (path.EndsWith("/signup"))
            {
                var user = users.Values.Single(value => value.Email == body.GetProperty("email").GetString());
                if (user.Name == "limited") return Json(429, new { error_code = "over_email_send_rate_limit" });
                await SeedAsync(connectionString, user);
                return Session(user);
            }
            if (path.EndsWith("/token"))
            {
                if (request.RequestUri.Query.Contains("refresh_token"))
                { RefreshRequests++; return Session(users.Values.Single(value => value.Id.ToString() == body.GetProperty("refresh_token").GetString()), false); }
                var user = users.Values.Single(value => value.Email == body.GetProperty("email").GetString());
                return body.GetProperty("password").GetString() == Password ? Session(user) : Json(400, new { error_code = "invalid_credentials" });
            }
            var token = request.Headers.Authorization?.Parameter;
            var authenticated = users.Values.Single(value => value.Token == token);
            if (await ScalarAsync<long>(connectionString, $"select count(*) from auth.users where id='{authenticated.Id}'") == 0)
                return Json(401, new { error_code = "user_not_found" });
            if (path.EndsWith("/user"))
            { UserRequests++; return Json(200, new { id = authenticated.Id, email = authenticated.Email, user_metadata = new { role = "administrador", empregador = true } }); }
            if (path.EndsWith("/profiles"))
            {
                ProfileRequests++;
                if (TemporaryProfileFailure || authenticated.Name == "denied") return Json(403, new { error_code = "42501" });
                if (authenticated.Name == "column") return Json(400, new { code = "42703" });
                if (authenticated.Name == "missing") return Json(200, Array.Empty<object>());
                var state = await ScalarAsync<string>(connectionString, $"select account_status from public.profiles where id='{authenticated.Id}'");
                var role = await ScalarAsync<string>(connectionString, $"select role from public.profiles where id='{authenticated.Id}'");
                return Json(200, new[] { new { id = authenticated.Name == "mismatch" ? Guid.NewGuid() : authenticated.Id, full_name = authenticated.Name, role, account_status = authenticated.Name == "inactive" ? "blocked" : state } });
            }
            if (path.EndsWith("/logout")) return new(HttpStatusCode.NoContent);
            throw new InvalidOperationException("Unexpected fixture request: " + path);
        }
        private static HttpResponseMessage Session(TestUser user, bool shortExpiry = true)
            => Json(200, new { access_token = user.Token, refresh_token = user.Id.ToString(), expires_in = user.Name == "refresh" && shortExpiry ? 30 : 3600 });
        private static HttpResponseMessage Json(int status, object value) => new((HttpStatusCode)status) { Content = JsonContent.Create(value) };
    }
}
