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
        var runtimeConnection = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Options = "-c role=lgvagas_runtime"
        }.ConnectionString;
        var users = new[] { "candidate", "employer", "admin", "missing", "denied", "column", "inactive", "mismatch", "refresh", "registered", "limited", "pending", "api-registered", "api-confirm" }
            .ToDictionary(name => name, name => new TestUser(name));
        foreach (var user in users.Values.Where(user => user.Name is not ("registered" or "limited" or "api-registered" or "api-confirm")))
            await SeedAsync(connectionString, user);
        await ExecuteAsync(connectionString, $"update public.profiles set role='administrador' where id='{users["admin"].Id}'");
        var handler = new AuthFixtureHandler(connectionString, users);
        var queries = new QueryMeasurements();
        var deletionHandler = new DeletionFixtureHandler(connectionString, users) { Fail = !serve };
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
                services.AddDbContext<PortalDbContext>(options => options.UseNpgsql(runtimeConnection).AddInterceptors(queries));
                services.AddHttpClient<SupabaseAuth>().ConfigurePrimaryHttpMessageHandler(() => handler);
                services.AddHttpClient<AccountLifecycleClient>().ConfigurePrimaryHttpMessageHandler(() => deletionHandler);
            });
        });
        if (serve)
        {
            factory.UseKestrel(5088);
            factory.StartServer();
            await File.WriteAllTextAsync("output/lifecycle-ui-fixture.json", JsonSerializer.Serialize(new
            {
                admin = users["admin"].Email, candidate = users["candidate"].Id, confirmacao = users["api-confirm"].Email,
                contaAdministrada = users["missing"].Id
            }));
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
        async Task<HttpResponseMessage> ApiWrite(HttpClient client, HttpMethod method, string route, HttpContent? body = null)
        {
            using var csrf = await client.GetFromJsonAsync<JsonDocument>("/api/v1/auth/csrf");
            using var request = new HttpRequestMessage(method, "/api/v1/" + route) { Content = body };
            request.Headers.Add("RequestVerificationToken", csrf!.RootElement.GetProperty("token").GetString());
            return await client.SendAsync(request);
        }

        using var apiAnon = Client();
        var home = await apiAnon.GetStringAsync("/");
        Check(new[] { "/novo/portal", "/novo/vagas", "/novo/servicos", "/novo/perfil",
            "/novo/entrar", "/novo/cadastro", "/novo/admin/acesso" }.All(url => home.Contains($"href=\"{url}\"")),
            "home and primary navigation lead to the API-backed pages by default");
        var configuracao = factory.Services.GetRequiredService<IConfiguration>();
        const string chaveNavegacao = "Frontend:UsarApiNaNavegacao";
        var navegacaoAnterior = configuracao[chaveNavegacao];
        try
        {
            configuracao[chaveNavegacao] = "false";
            var homeLegada = await apiAnon.GetStringAsync("/");
            Check(new[] { "/Portal/Vagas", "/Portal/Servicos", "/Portal/Perfil", "/Account/Login",
                "/Account/Register", "/Admin/Acesso" }.All(url => homeLegada.Contains($"href=\"{url}\"")) &&
                !homeLegada.Contains("href=\"/novo/vagas\"") &&
                (await apiAnon.GetAsync("/novo/vagas")).StatusCode == HttpStatusCode.OK,
                "switching navigation back to Razor leaves direct API-backed pages reachable");
        }
        finally
        {
            configuracao[chaveNavegacao] = navegacaoAnterior;
        }
        using var acessoGestao = await apiAnon.GetAsync("/novo/gestao/SolicitarPermissao?tipo=Servico");
        Check(acessoGestao.StatusCode == HttpStatusCode.Redirect &&
              Uri.UnescapeDataString(acessoGestao.Headers.Location!.OriginalString) ==
                  "/novo/entrar?returnUrl=/novo/gestao/SolicitarPermissao?tipo=Servico",
            "private management pages use the API-backed sign-in and retain the requested route and filter");
        using var acessoAdmin = await apiAnon.GetAsync("/novo/admin/Moderacao");
        Check(acessoAdmin.StatusCode == HttpStatusCode.Redirect &&
              acessoAdmin.Headers.Location?.OriginalString == "/novo/admin/acesso",
            "private administration pages use the API-backed administrator sign-in");
        Check((await apiAnon.GetAsync("/api/v1/me/perfil")).StatusCode == HttpStatusCode.Unauthorized,
            "private API sends 401 without a login redirect");
        Check((await apiAnon.PostAsJsonAsync("/api/v1/auth/sessao", new { email = users["candidate"].Email, senha = Password }))
            .StatusCode == HttpStatusCode.BadRequest, "API login requires antiforgery");
        using var apiConta = Client();
        using var apiCadastro = await ApiWrite(apiConta, HttpMethod.Post, "auth/cadastro", JsonContent.Create(new
        {
            nomeCompleto = "Conta da API", email = users["api-registered"].Email, senha = Password, confirmarSenha = Password
        }));
        Check(apiCadastro.StatusCode == HttpStatusCode.Created &&
              (await apiConta.GetAsync("/Account/MinhaConta")).StatusCode == HttpStatusCode.OK,
            "API registration creates the same cookie recognized by MVC");
        const string novaSenha = "LocalFixtureNova123!";
        Check((await ApiWrite(apiConta, HttpMethod.Put, "auth/senha", JsonContent.Create(new
        {
            senhaAtual = Password, novaSenha, confirmacao = novaSenha
        }))).StatusCode == HttpStatusCode.NoContent && users["api-registered"].CurrentPassword == novaSenha,
            "API changes the password through the shared auth transport");
        var logouts = handler.LogoutRequests;
        Check((await ApiWrite(apiConta, HttpMethod.Delete, "auth/sessao")).StatusCode == HttpStatusCode.NoContent &&
              (await apiConta.GetAsync("/api/v1/auth/sessao")).StatusCode == HttpStatusCode.Unauthorized &&
              handler.LogoutRequests == logouts + 1, "API logout calls Supabase and removes the cookie");
        using var wrongApiLogin = await ApiWrite(apiConta, HttpMethod.Post, "auth/sessao", JsonContent.Create(new
        {
            email = users["api-registered"].Email, senha = Password
        }));
        Check(wrongApiLogin.StatusCode == HttpStatusCode.Unauthorized, "old password no longer logs in through the API");
        using var loginApi = await ApiWrite(apiConta, HttpMethod.Post, "auth/sessao", JsonContent.Create(new
        {
            email = users["api-registered"].Email, senha = novaSenha, returnUrl = "https://example.invalid"
        }));
        using var destinoApi = await loginApi.Content.ReadFromJsonAsync<JsonDocument>();
        Check(loginApi.StatusCode == HttpStatusCode.OK && destinoApi!.RootElement.GetProperty("destino").ValueKind == JsonValueKind.Null,
            "API login accepts the new password and discards an external return URL");
        Check((await ApiWrite(apiAnon, HttpMethod.Post, "auth/cadastro", JsonContent.Create(new
        {
            nomeCompleto = "Aguardando confirmação", email = users["api-confirm"].Email, senha = Password, confirmarSenha = Password
        }))).StatusCode == HttpStatusCode.Accepted &&
              (await apiAnon.GetAsync("/api/v1/auth/sessao")).StatusCode == HttpStatusCode.Unauthorized,
            "signup awaiting email confirmation returns 202 without opening a session");
        Check((await ApiWrite(apiAnon, HttpMethod.Post, "auth/sessao-admin", JsonContent.Create(new
        {
            email = users["candidate"].Email, senha = Password
        }))).StatusCode == HttpStatusCode.Forbidden, "an ordinary account cannot start an administrative session");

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
        using var visitante = Client();
        const string filtroVagas = "?busca=auditoria%20HTTP&modalidade=Remoto";
        using var vagasPublicas = await visitante.GetFromJsonAsync<JsonDocument>("/api/v1/vagas" + filtroVagas);
        var item = vagasPublicas!.RootElement.GetProperty("itens").EnumerateArray().Single();
        Check(item.GetProperty("id").GetGuid() == job && !item.TryGetProperty("autorId", out _),
            "public jobs API filters persisted jobs and returns a summary DTO");
        Check((await visitante.GetStringAsync("/Portal/Vagas" + filtroVagas)).Contains($"/Portal/Vaga/{job}"),
            "Razor listing returns the same persisted job for the same filters");
        using var vazias = await visitante.GetFromJsonAsync<JsonDocument>("/api/v1/vagas?busca=auditoria%20HTTP&modalidade=Presencial");
        Check(vazias!.RootElement.GetProperty("itens").GetArrayLength() == 0,
            "public jobs API returns an empty list for mismatched modality");
        Check((await visitante.GetStringAsync("/novo/vagas" + filtroVagas)).Contains("data-api=\"/api/v1/vagas\""),
            "preview uses the API with the legacy listing still reachable");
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
        using var detalhesPublicos = await visitante.GetFromJsonAsync<JsonDocument>($"/api/v1/vagas/{job}");
        using var detalhesCandidato = await candidate.GetFromJsonAsync<JsonDocument>($"/api/v1/vagas/{job}");
        Check(!detalhesPublicos!.RootElement.GetProperty("jaCandidatou").GetBoolean() &&
              detalhesCandidato!.RootElement.GetProperty("jaCandidatou").GetBoolean(),
            "the job detail only shows application state to the corresponding user");
        var previewVaga = await candidate.GetStringAsync($"/novo/vagas/{job}");
        Check(previewVaga.Contains("data-tela=\"vaga\"") && previewVaga.Contains($"href=\"/Portal/Vaga/{job}\""),
            "job preview still links to the original details");
        using var perfilApi = await candidate.GetFromJsonAsync<JsonDocument>("/api/v1/me/perfil");
        Check(perfilApi!.RootElement.GetProperty("perfil").GetProperty("apresentacao").GetString() == "Dados do próprio candidato",
            "MVC cookie and saved profile are accessible through the private API");
        Check((await ApiWrite(candidate, HttpMethod.Put, "me/perfil", JsonContent.Create(new { area = "Área gravada pela API" })))
            .StatusCode == HttpStatusCode.OK &&
            WebUtility.HtmlDecode(await candidate.GetStringAsync("/Portal/Perfil")).Contains("Área gravada pela API"),
            "profile saved through the API is visible in Razor");

        static MultipartFormDataContent Pdf(byte[] bytes)
        {
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new("application/pdf");
            form.Add(file, "arquivo", "fixture.pdf");
            return form;
        }
        var pdf = "%PDF-1.4\nprivate fixture\n%%EOF\n"u8.ToArray();
        Check((await ApiWrite(candidate, HttpMethod.Put, "me/curriculo", Pdf(pdf))).StatusCode == HttpStatusCode.NoContent &&
              (await candidate.GetByteArrayAsync("/Portal/Curriculo")).SequenceEqual(pdf),
            "PDF uploaded through the API can be downloaded through the original MVC route");
        Check((await ApiWrite(candidate, HttpMethod.Put, "me/curriculo", Pdf("not a PDF document"u8.ToArray())))
            .StatusCode == HttpStatusCode.BadRequest, "invalid PDF replacement is rejected");
        Check((await ApiWrite(candidate, HttpMethod.Put, "me/curriculo", Pdf(new byte[CurriculoValidator.MaxBytes + 1])))
            .StatusCode == HttpStatusCode.RequestEntityTooLarge, "oversized PDF replacement returns 413");
        using var curriculoApi = await candidate.GetAsync("/api/v1/me/curriculo");
        Check(curriculoApi.Headers.CacheControl?.NoStore == true && curriculoApi.Content.Headers.ContentDisposition?.DispositionType == "attachment" &&
              (await curriculoApi.Content.ReadAsByteArrayAsync()).SequenceEqual(pdf) &&
              (await employer.GetAsync("/api/v1/me/curriculo")).StatusCode == HttpStatusCode.NotFound,
            "PDF stays private and an invalid replacement preserves the previous file");

        var favorito = $"me/favoritos/{job}";
        Check((await ApiWrite(candidate, HttpMethod.Put, favorito)).StatusCode == HttpStatusCode.NoContent &&
              (await ApiWrite(candidate, HttpMethod.Put, favorito)).StatusCode == HttpStatusCode.NoContent &&
              (await candidate.GetStringAsync("/Portal/Salvas")).Contains(job.ToString()),
            "repeated PUT saves a single favorite shared with Razor");
        using var favoritosDoOutro = await employer.GetFromJsonAsync<JsonDocument>("/api/v1/me/favoritos");
        Check(favoritosDoOutro!.RootElement.GetProperty("itens").GetArrayLength() == 0 &&
              (await ApiWrite(candidate, HttpMethod.Delete, favorito)).StatusCode == HttpStatusCode.NoContent &&
              (await ApiWrite(candidate, HttpMethod.Delete, favorito)).StatusCode == HttpStatusCode.NoContent &&
              !(await candidate.GetStringAsync("/Portal/Salvas")).Contains(job.ToString()),
            "favorites are private and repeated DELETE leaves the favorite removed");

        var portfolio = $"/api/v1/portfolio/{users["candidate"].Id}";
        Check((await visitante.GetAsync(portfolio)).StatusCode == HttpStatusCode.NotFound &&
              (await admin.GetAsync(portfolio)).StatusCode == HttpStatusCode.NotFound,
            "the API conceals private portfolios from visitors and other authenticated users");
        using var portfolioPrivado = await candidate.GetAsync(portfolio);
        using var perfilPrivado = await portfolioPrivado.Content.ReadFromJsonAsync<JsonDocument>();
        Check(portfolioPrivado.StatusCode == HttpStatusCode.OK && portfolioPrivado.Headers.CacheControl?.NoStore == true &&
              perfilPrivado!.RootElement.GetProperty("titular").GetBoolean() &&
              !perfilPrivado.RootElement.GetProperty("publico").GetBoolean(), "the owner can preview a private portfolio without caching");
        Check((await Post(candidate, "/Portal/Perfil", "/Portal/Perfil", new()
        {
            ["Publico"] = "true", ["TituloProfissional"] = "Portfólio de auditoria",
            ["LinkedInUrl"] = "https://www.linkedin.com/in/fixture"
        })).StatusCode == HttpStatusCode.Redirect, "fixture owner publishes the portfolio through MVC");
        using var portfolioPublico = await visitante.GetFromJsonAsync<JsonDocument>(portfolio);
        Check(portfolioPublico!.RootElement.GetProperty("publico").GetBoolean() &&
              !portfolioPublico.RootElement.GetProperty("titular").GetBoolean() &&
              !portfolioPublico.RootElement.TryGetProperty("usuarioId", out _) &&
              portfolioPublico.RootElement.GetProperty("linkedInUrl").GetString() == "https://www.linkedin.com/in/fixture",
            "public portfolios expose professional fields and validated links");

        var servicoPublicado = await Post(admin, "/Portal/PublicarServico", "/Portal/PublicarServico", new()
        {
            ["Titulo"] = "Serviço de auditoria HTTP", ["Categoria"] = "Tecnologia", ["Cidade"] = "Cidade de teste",
            ["Descricao"] = "Serviço cadastrado no PostgreSQL usado exclusivamente pelos testes."
        });
        Check(servicoPublicado.StatusCode == HttpStatusCode.Redirect, "fixture administrator publishes a service through MVC");
        using var servicosPublicos = await visitante.GetFromJsonAsync<JsonDocument>("/api/v1/servicos?busca=auditoria%20HTTP&categoria=Tecnologia");
        var servicoId = servicosPublicos!.RootElement.GetProperty("itens").EnumerateArray().Single().GetProperty("id").GetGuid();
        using var servicoPublico = await visitante.GetFromJsonAsync<JsonDocument>($"/api/v1/servicos/{servicoId}");
        Check(servicoPublico!.RootElement.GetProperty("servico").GetProperty("titulo").GetString() == "Serviço de auditoria HTTP" &&
              !servicoPublico.RootElement.GetProperty("titular").GetBoolean() &&
              (await visitante.GetStringAsync("/Portal/Servicos?categoria=Tecnologia")).Contains(servicoId.ToString()),
            "the catalog and service detail read the same service as Razor");
        using var painelPublico = await visitante.GetFromJsonAsync<JsonDocument>("/api/v1/portal/resumo");
        using var painelCandidato = await candidate.GetFromJsonAsync<JsonDocument>("/api/v1/portal/resumo");
        Check(painelPublico!.RootElement.GetProperty("totalServicos").GetInt32() > 0 &&
              painelPublico.RootElement.GetProperty("minhasCandidaturas").GetInt32() == 0 &&
              painelCandidato!.RootElement.GetProperty("minhasCandidaturas").GetInt32() == 1,
            "dashboard counts personal applications only for the signed-in account");
        async Task<HttpStatusCode> Enviar(HttpClient cliente, HttpMethod metodo, string caminho, object? dados = null)
        {
            using var resposta = await ApiWrite(cliente, metodo, caminho, dados is null ? null : JsonContent.Create(dados));
            return resposta.StatusCode;
        }
        async Task<Guid> Criar(HttpClient cliente, string caminho, object dados)
        {
            using var resposta = await ApiWrite(cliente, HttpMethod.Post, caminho, JsonContent.Create(dados));
            Check(resposta.StatusCode == HttpStatusCode.Created, "created through API: " + caminho);
            using var criado = await resposta.Content.ReadFromJsonAsync<JsonDocument>();
            return criado!.RootElement.GetProperty("id").GetGuid();
        }

        var vagaApi = new
        {
            titulo = "Vaga criada pela API de gestão", empresa = "Empresa API", cidade = "Cidade de teste",
            modalidade = "Remoto", tipoContrato = "CLT", descricao = "Vaga de fixture cadastrada pela nova API de gestão."
        };
        Check(await Enviar(candidate, HttpMethod.Post, "vagas", vagaApi) == HttpStatusCode.Forbidden,
            "API publication requires approval by announcement type");
        var dadosPermissao = new { tipo = "Servico", justificativa = "Solicitação exclusiva da suíte em banco local." };
        var permissaoApi = await Criar(candidate, "me/permissoes", dadosPermissao);
        Check(await Enviar(candidate, HttpMethod.Post, "me/permissoes", dadosPermissao) == HttpStatusCode.Conflict &&
              (await candidate.GetStringAsync("/Portal/SolicitarPermissao?tipo=Servico")).Contains("Pendente"),
            "duplicate publishing permission returns conflict and Razor reads the pending request");
        using var permissaoApiJson = await candidate.GetFromJsonAsync<JsonDocument>("/api/v1/me/permissoes?tipo=Servico");
        Check(permissaoApiJson!.RootElement.GetProperty("pedido").GetProperty("id").GetGuid() == permissaoApi,
            "the permission API returns only the caller's request");
        var vagaGestao = await Criar(employer, "vagas", vagaApi);
        var rotaVaga = $"vagas/{vagaGestao}";
        queries.Reset();
        var paginaEdicao = await employer.GetStringAsync($"/novo/gestao/EditarVaga/{vagaGestao}");
        Check(queries.Count == 0 && paginaEdicao.Contains($"data-previa-api=\"{rotaVaga}/edicao\"") &&
              !paginaEdicao.Contains(vagaApi.titulo),
            "the management preview delegates form data to the API without querying it in Razor");
        using var edicaoApi = await employer.GetFromJsonAsync<JsonDocument>($"/api/v1/{rotaVaga}/edicao");
        Check(edicaoApi!.RootElement.GetProperty("titulo").GetString() == vagaApi.titulo &&
              (await candidate.GetAsync($"/api/v1/{rotaVaga}/edicao")).StatusCode == HttpStatusCode.Forbidden,
            "only the job owner can read editable data through the API");
        Check(paginaEdicao.Contains("data-gestao-previa=\"true\"") && paginaEdicao.Contains($"/Portal/EditarVaga/{vagaGestao}") &&
              await Enviar(candidate, HttpMethod.Put, rotaVaga, vagaApi) == HttpStatusCode.Forbidden,
            "the editing preview coexists with Razor and the API denies edits by other users");
        Check(await Enviar(employer, HttpMethod.Put, rotaVaga, vagaApi with { titulo = "Vaga alterada pela API" }) == HttpStatusCode.NoContent &&
              (await visitante.GetStringAsync($"/Portal/Vaga/{vagaGestao}")).Contains("Vaga alterada pela API"),
            "editing a job through the API is visible in its original page");
        Check((await candidate.GetAsync($"/api/v1/{rotaVaga}/formulario-candidatura")).StatusCode == HttpStatusCode.OK &&
              (await employer.GetAsync($"/api/v1/{rotaVaga}/formulario-candidatura")).StatusCode == HttpStatusCode.BadRequest,
            "application preview uses the existing eligibility rules");
        var candidaturaGestao = await Criar(candidate, rotaVaga + "/candidaturas", new { mensagem = "Candidatura da API." });
        Check(await Enviar(candidate, HttpMethod.Post, rotaVaga + "/candidaturas", new { mensagem = "Candidatura repetida." }) == HttpStatusCode.Conflict &&
              (await candidate.GetAsync("/api/v1/" + rotaVaga + "/candidaturas")).StatusCode == HttpStatusCode.Forbidden,
            "duplicate applications conflict and the candidate cannot open the hiring list");
        using var listaGestor = await employer.GetFromJsonAsync<JsonDocument>("/api/v1/" + rotaVaga + "/candidaturas");
        Check(listaGestor!.RootElement.GetProperty("itens").EnumerateArray().Single().GetProperty("id").GetGuid() == candidaturaGestao &&
              await Enviar(employer, HttpMethod.Patch, $"candidaturas/{candidaturaGestao}/status", new { status = "Aprovada" }) == HttpStatusCode.Conflict &&
              await Enviar(employer, HttpMethod.Patch, $"candidaturas/{candidaturaGestao}/status", new { status = "Em análise" }) == HttpStatusCode.NoContent,
            "job owner sees the candidate and state transitions must follow the existing rules");
        Check(await Enviar(candidate, HttpMethod.Post, $"candidaturas/{candidaturaGestao}/cancelamento") == HttpStatusCode.NoContent &&
              (await candidate.GetStringAsync("/api/v1/me/candidaturas")).Contains("Cancelada"),
            "candidate cancellation is recorded in history");
        Check(await Enviar(employer, HttpMethod.Patch, rotaVaga + "/status", new { status = "paused" }) == HttpStatusCode.NoContent &&
              await Enviar(employer, HttpMethod.Patch, rotaVaga + "/status", new { status = "paused" }) == HttpStatusCode.NoContent &&
              (await visitante.GetAsync("/api/v1/" + rotaVaga)).StatusCode == HttpStatusCode.NotFound &&
              await Enviar(employer, HttpMethod.Patch, rotaVaga + "/status", new { status = "published" }) == HttpStatusCode.NoContent &&
              (await visitante.GetAsync("/api/v1/" + rotaVaga)).StatusCode == HttpStatusCode.OK,
            "explicit job pause is repeatable and reactivation restores public visibility");
        Check(await Enviar(employer, HttpMethod.Delete, rotaVaga) == HttpStatusCode.NoContent &&
              (await candidate.GetStringAsync("/api/v1/me/candidaturas")).Contains(candidaturaGestao.ToString()),
            "withdrawing a job preserves applications in history");

        var servicoApi = new
        {
            titulo = "Serviço publicado pela API", categoria = "Tecnologia", cidade = "Cidade de teste",
            descricao = "Serviço de teste usado para exercitar o fluxo completo pela API."
        };
        var servicoGestao = await Criar(admin, "servicos", servicoApi);
        var rotaServico = $"servicos/{servicoGestao}";
        var pedidoDados = new { mensagem = "Gostaria de solicitar este serviço no ambiente de teste." };
        Check((await candidate.GetAsync($"/api/v1/{rotaServico}/formulario-solicitacao")).StatusCode == HttpStatusCode.OK &&
              (await admin.GetAsync($"/api/v1/{rotaServico}/formulario-solicitacao")).StatusCode == HttpStatusCode.BadRequest,
            "service request preview uses the existing eligibility rules");
        Check(await Enviar(admin, HttpMethod.Post, rotaServico + "/solicitacoes", pedidoDados) == HttpStatusCode.BadRequest &&
              await Enviar(employer, HttpMethod.Put, rotaServico, servicoApi) == HttpStatusCode.Forbidden &&
              await Enviar(admin, HttpMethod.Put, rotaServico, servicoApi with { titulo = "Serviço alterado pela API" }) == HttpStatusCode.NoContent,
            "service owner may edit a service but cannot request it, and another user cannot edit");
        var pedidoGestao = await Criar(candidate, rotaServico + "/solicitacoes", pedidoDados);
        using var recebidasApi = await admin.GetFromJsonAsync<JsonDocument>("/api/v1/me/solicitacoes");
        Check(recebidasApi!.RootElement.GetProperty("recebidas").EnumerateArray().Any(item => item.GetProperty("id").GetGuid() == pedidoGestao) &&
              await Enviar(candidate, HttpMethod.Post, rotaServico + "/solicitacoes", pedidoDados) == HttpStatusCode.Conflict &&
              await Enviar(candidate, HttpMethod.Patch, $"solicitacoes/{pedidoGestao}/status", new { status = "Em atendimento" }) == HttpStatusCode.Forbidden &&
              await Enviar(admin, HttpMethod.Patch, $"solicitacoes/{pedidoGestao}/status", new { status = "Em atendimento" }) == HttpStatusCode.NoContent,
            "the provider sees and updates incoming requests, and duplicate requests conflict");
        Check(await Enviar(admin, HttpMethod.Patch, rotaServico + "/status", new { status = "paused" }) == HttpStatusCode.NoContent &&
              await Enviar(admin, HttpMethod.Delete, rotaServico) == HttpStatusCode.NoContent &&
              (await candidate.GetStringAsync("/api/v1/me/solicitacoes")).Contains(pedidoGestao.ToString()),
            "paused and withdrawn services preserve requests in participant history");

        Check((await visitante.GetAsync("/api/v1/admin/resumo")).StatusCode == HttpStatusCode.Unauthorized &&
              (await candidate.GetAsync("/api/v1/admin/resumo")).StatusCode == HttpStatusCode.Forbidden &&
              (await candidate.GetAsync("/novo/admin/Usuarios")).StatusCode == HttpStatusCode.Forbidden,
            "administration requires the administrator role on both the API and the preview");
        queries.Reset();
        var paginaAdmin = await admin.GetStringAsync("/novo/admin");
        var paginaModeracao = await admin.GetStringAsync("/novo/admin/Moderacao");
        var paginaUsuarios = await admin.GetStringAsync("/novo/admin/Usuarios?busca=fixture");
        Check(queries.Count == 0 && paginaAdmin.Contains("data-previa-api=\"admin/resumo\"") &&
              paginaModeracao.Contains("data-previa-api=\"admin/moderacao\"") &&
              paginaUsuarios.Contains("data-previa-api=\"admin/usuarios?busca=fixture\""),
            "admin previews delegate their initial data to the API without querying it in Razor");
        Check((await admin.GetStringAsync("/Admin")).Contains("Aprovar"),
            "the original administration dashboard still displays the pending request");
        using var semCsrfAdmin = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/permissoes/{permissaoApi}")
        {
            Content = JsonContent.Create(new { decisao = "Aprovada" })
        };
        Check((await admin.SendAsync(semCsrfAdmin)).StatusCode == HttpStatusCode.BadRequest,
            "approving permissions through the API requires antiforgery");
        var permissaoAdmin = $"admin/permissoes/{permissaoApi}";
        Check(await Enviar(candidate, HttpMethod.Patch, permissaoAdmin, new { decisao = "Aprovada" }) == HttpStatusCode.Forbidden &&
              await Enviar(admin, HttpMethod.Patch, permissaoAdmin, new { decisao = "Aprovada", observacao = "Aprovada no fixture." }) == HttpStatusCode.NoContent,
            "only a validated administrator can decide a publishing request");
        using var resumoAdmin = await admin.GetFromJsonAsync<JsonDocument>("/api/v1/admin/resumo");
        Check(resumoAdmin!.RootElement.GetProperty("solicitacoes").EnumerateArray().Any(item =>
              item.GetProperty("id").GetGuid() == permissaoApi && item.GetProperty("status").GetString() == "Aprovada"),
            "admin summary exposes the decision persisted through the API");

        var moderarVaga = $"admin/vagas/{job}";
        Check(await Enviar(admin, HttpMethod.Patch, moderarVaga, new { status = "paused" }) == HttpStatusCode.NoContent &&
              await Enviar(admin, HttpMethod.Patch, moderarVaga, new { status = "paused" }) == HttpStatusCode.NoContent &&
              await Enviar(employer, HttpMethod.Patch, $"vagas/{job}/status", new { status = "published" }) == HttpStatusCode.Forbidden &&
              (await visitante.GetAsync($"/api/v1/vagas/{job}")).StatusCode == HttpStatusCode.NotFound,
            "admin pause is repeatable and cannot be undone by the publisher");
        using var listaModeracao = await admin.GetFromJsonAsync<JsonDocument>("/api/v1/admin/moderacao");
        Check(listaModeracao!.RootElement.GetProperty("vagas").EnumerateArray().Any(item =>
              item.GetProperty("vaga").GetProperty("id").GetGuid() == job && item.GetProperty("bloqueadaPelaModeracao").GetBoolean()) &&
              await Enviar(admin, HttpMethod.Patch, moderarVaga, new { status = "published" }) == HttpStatusCode.NoContent,
            "moderation API reads the block and restores visibility when authorized");
        Check(await Enviar(admin, HttpMethod.Patch, $"admin/servicos/{servicoId}", new { status = "paused" }) == HttpStatusCode.NoContent &&
              await Enviar(admin, HttpMethod.Delete, $"admin/servicos/{servicoId}") == HttpStatusCode.NoContent &&
              (await visitante.GetAsync($"/api/v1/servicos/{servicoId}")).StatusCode == HttpStatusCode.NotFound,
            "admin service moderation and withdrawal are persisted");

        var forbiddenEdit = await Post(candidate, "/Portal/Perfil", "/Portal/EditarVaga/" + job, new());
        Check(forbiddenEdit.StatusCode == HttpStatusCode.Forbidden, "candidate cannot edit employer job");
        await QueryMeasurements.SeedAsync(connectionString, users["admin"].Id, users["admin"].SessionId, job);
        await ExecuteAsync(connectionString, $"update public.jobs set status='closed' where id='{job}'");
        using var fechadas = await visitante.GetFromJsonAsync<JsonDocument>("/api/v1/vagas" + filtroVagas);
        Check(fechadas!.RootElement.GetProperty("itens").GetArrayLength() == 0,
            "public jobs API stops listing a job when it is closed");
        Check((await visitante.GetAsync($"/api/v1/vagas/{job}")).StatusCode == HttpStatusCode.NotFound &&
              (await employer.GetAsync($"/api/v1/vagas/{job}")).StatusCode == HttpStatusCode.OK,
            "job detail preserves the role-based visibility of closed jobs");
        Check((await Post(employer, "/Portal/MeusAnuncios", "/Portal/AlterarVaga/" + job, new())).StatusCode == HttpStatusCode.Conflict,
            "owner cannot reopen a permanently closed job");
        Check((await Post(admin, "/Admin/Moderacao", "/Admin/ModeracaoVaga/" + job, new())).StatusCode == HttpStatusCode.Conflict,
            "moderation cannot reopen a permanently closed job");
        Check(await Enviar(admin, HttpMethod.Patch, moderarVaga, new { status = "published" }) == HttpStatusCode.Conflict,
            "admin API also refuses to reopen a permanently closed job");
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
        var idContaApi = users["api-registered"].Id;
        var estadoApi = $"admin/usuarios/{idContaApi}/estado";
        var excluirApi = $"admin/usuarios/{idContaApi}/exclusao";
        using var contasApi = await admin.GetFromJsonAsync<JsonDocument>("/api/v1/admin/usuarios?busca=api-registered&pagina=999");
        var contaPaginada = contasApi!.RootElement.GetProperty("itens").EnumerateArray().Single();
        Check(contasApi.RootElement.GetProperty("pagina").GetInt32() == 1 &&
              contaPaginada.GetProperty("id").GetGuid() == idContaApi && contaPaginada.GetProperty("email").GetString() == "E-mail privado",
            "admin API search clamps the page and preserves email privacy");
        Check(await Enviar(admin, HttpMethod.Patch, estadoApi, new { ativa = false, confirmacao = "DESATIVAR" }) == HttpStatusCode.NoContent &&
              (await apiConta.GetAsync("/api/v1/auth/sessao")).StatusCode == HttpStatusCode.Unauthorized &&
              await Enviar(admin, HttpMethod.Patch, estadoApi, new { ativa = true, confirmacao = "REATIVAR" }) == HttpStatusCode.NoContent &&
              await Enviar(apiConta, HttpMethod.Post, "auth/sessao", new { email = users["api-registered"].Email, senha = novaSenha }) == HttpStatusCode.OK,
            "admin account deactivation revokes access and reactivation lets the same user sign in again");
        Check(await Enviar(admin, HttpMethod.Post, excluirApi, new { confirmacao = "excluir" }) == HttpStatusCode.BadRequest &&
              await Enviar(admin, HttpMethod.Post, $"admin/usuarios/{users["admin"].Id}/exclusao", new { confirmacao = "EXCLUIR" }) == HttpStatusCode.Forbidden &&
              await Enviar(unprivileged, HttpMethod.Post, excluirApi, new { confirmacao = "EXCLUIR" }) == HttpStatusCode.Forbidden,
            "admin API enforces exact confirmation and protects self-deletion and ordinary requests");
        using var exclusaoApiFalha = await ApiWrite(admin, HttpMethod.Post, excluirApi, JsonContent.Create(new { confirmacao = "EXCLUIR" }));
        Check(exclusaoApiFalha.StatusCode == HttpStatusCode.ServiceUnavailable &&
              (await exclusaoApiFalha.Content.ReadAsStringAsync()).Contains("não foi confirmada") &&
              (await apiConta.GetAsync("/api/v1/auth/sessao")).StatusCode == HttpStatusCode.OK,
            "API relays a deletion failure without removing access or announcing success");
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
        using var exclusaoApi = await ApiWrite(admin, HttpMethod.Post, excluirApi, JsonContent.Create(new { confirmacao = "EXCLUIR" }));
        using var exclusaoJson = await exclusaoApi.Content.ReadFromJsonAsync<JsonDocument>();
        Check(exclusaoApi.StatusCode == HttpStatusCode.OK && exclusaoJson!.RootElement.GetProperty("deleted").GetBoolean() &&
              !(await admin.GetStringAsync("/api/v1/admin/usuarios?busca=api-registered")).Contains(idContaApi.ToString()) &&
              (await apiConta.GetAsync("/api/v1/auth/sessao")).StatusCode == HttpStatusCode.Unauthorized,
            "confirmed API deletion removes a fixture account and its old cookie stops working");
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
        public string CurrentPassword { get; set; } = Password;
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
        public int LogoutRequests { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content is null ? default : await request.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (path.EndsWith("/signup"))
            {
                var user = users.Values.Single(value => value.Email == body.GetProperty("email").GetString());
                if (user.Name == "limited") return Json(429, new { error_code = "over_email_send_rate_limit" });
                if (user.Name == "api-confirm") return Json(200, new { });
                await SeedAsync(connectionString, user);
                return Session(user);
            }
            if (path.EndsWith("/token"))
            {
                if (request.RequestUri.Query.Contains("refresh_token"))
                { RefreshRequests++; return Session(users.Values.Single(value => value.Id.ToString() == body.GetProperty("refresh_token").GetString()), false); }
                var user = users.Values.Single(value => value.Email == body.GetProperty("email").GetString());
                return body.GetProperty("password").GetString() == user.CurrentPassword ? Session(user) : Json(400, new { error_code = "invalid_credentials" });
            }
            var token = request.Headers.Authorization?.Parameter;
            var authenticated = users.Values.Single(value => value.Token == token);
            if (await ScalarAsync<long>(connectionString, $"select count(*) from auth.users where id='{authenticated.Id}'") == 0)
                return Json(401, new { error_code = "user_not_found" });
            if (path.EndsWith("/user"))
            {
                if (request.Method == HttpMethod.Put)
                {
                    if (body.GetProperty("current_password").GetString() != authenticated.CurrentPassword)
                        return Json(400, new { error_code = "invalid_credentials" });
                    authenticated.CurrentPassword = body.GetProperty("password").GetString()!;
                }
                else UserRequests++;
                return Json(200, new { id = authenticated.Id, email = authenticated.Email, user_metadata = new { role = "administrador", empregador = true } });
            }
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
            if (path.EndsWith("/logout")) { LogoutRequests++; return new(HttpStatusCode.NoContent); }
            throw new InvalidOperationException("Unexpected fixture request: " + path);
        }
        private static HttpResponseMessage Session(TestUser user, bool shortExpiry = true)
            => Json(200, new { access_token = user.Token, refresh_token = user.Id.ToString(), expires_in = user.Name == "refresh" && shortExpiry ? 30 : 3600 });
        private static HttpResponseMessage Json(int status, object value) => new((HttpStatusCode)status) { Content = JsonContent.Create(value) };
    }
}
