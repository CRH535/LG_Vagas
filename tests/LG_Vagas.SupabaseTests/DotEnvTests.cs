using LG_Vagas.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

public static class DotEnvTests
{
    public static void Run()
    {
        var fixture = Path.Combine(Path.GetTempPath(), "lgvagas-dotenv-" + Guid.NewGuid().ToString("N"));
        var contentRoot = Path.Combine(fixture, "LG_Vagas", "LG_Vagas");
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(Path.Combine(contentRoot, "wwwroot"));
        File.WriteAllText(Path.Combine(contentRoot, "LG_Vagas.csproj"), "<Project />");
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("FAIL dotenv: " + message);
            checks++;
            Console.WriteLine("PASS dotenv: " + message);
        }
        void Rejected(Action action, string message, string expected)
        {
            try { action(); throw new Exception("FAIL dotenv: " + message); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains(expected), message); }
        }
        ConfigurationManager Configuration() => new()
        {
            ["Supabase:Url"] = "https://existing.invalid",
            ["Supabase:PublishableKey"] = "sb_publishable_existing",
            ["ConnectionStrings:SupabasePostgres"] = "Host=existing.invalid;Username=postgres",
            ["urls"] = "http://localhost:5187"
        };
        string EnvFile(string url) => "Supabase__Url=" + url + "\nSupabase__PublishableKey=sb_publishable_fixture\n" +
            @"ConnectionStrings__SupabasePostgres='Host=localhost;Username=lgvagas_runtime;Password=Password$with#symbols\and spaces;Root Certificate=certs/supabase-ca.crt'" + "\n";

        using var missing = Configuration();
        Rejected(() => missing.AddLocalDotEnv(contentRoot), "missing file rejects alternative credentials", ".env não encontrado");

        const string password = @"Password$with#symbols\and spaces";
        File.WriteAllText(Path.Combine(fixture, ".env"),
            "# Portable configuration\n" + EnvFile("https://file.invalid") +
            "LGVAGAS_DOTENV_TEST__Repeated=first\nLGVAGAS_DOTENV_TEST__Repeated=last\n");
        using var root = Configuration();
        Check(root.AddLocalDotEnv(contentRoot) == fixture, "finds repository .env from the application directory");
        Check(root["Supabase:Url"] == "https://file.invalid", "file overrides existing settings and maps double underscores");
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(root.GetConnectionString("SupabasePostgres"));
        Check(connection.Password == password,
            "quoted credentials preserve dollar, hash, spaces and backslashes");
        Check(connection.RootCertificate == Path.Combine(fixture, "certs", "supabase-ca.crt"),
            "certificate path is portable and shared by all connection consumers");
        Check(root["urls"] == "http://localhost:5187", "unrelated host configuration is preserved");
        Check(root["LGVAGAS_DOTENV_TEST:Repeated"] == "last", "last duplicate assignment wins");
        Check(Environment.GetEnvironmentVariable("LGVAGAS_DOTENV_TEST__Repeated") is null,
            "loading does not mutate process environment");

        const string variable = "Supabase__Url";
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, "https://environment.invalid");
            using var environment = Configuration();
            environment.AddEnvironmentVariables();
            environment.AddLocalDotEnv(contentRoot);
            Check(environment["Supabase:Url"] == "https://file.invalid", "process environment cannot override file credentials");
            using var commandLine = Configuration();
            commandLine.AddCommandLine(["--Supabase:Url=https://command-line.invalid"]);
            commandLine.AddLocalDotEnv(contentRoot);
            Check(commandLine["Supabase:Url"] == "https://file.invalid", "command line cannot override file credentials");
        }
        finally { Environment.SetEnvironmentVariable(variable, previous); }

        var unrelated = Path.Combine(fixture, "unrelated", "application");
        Directory.CreateDirectory(unrelated);
        using var outside = Configuration();
        Rejected(() => outside.AddLocalDotEnv(unrelated), "does not search arbitrary ancestor directories", ".env não encontrado");

        File.WriteAllText(Path.Combine(contentRoot, ".env"), EnvFile("https://project.invalid"));
        using var project = Configuration();
        Check(project.AddLocalDotEnv(contentRoot) == contentRoot && project["Supabase:Url"] == "https://project.invalid",
            "application-local file takes precedence over repository file");

        foreach (var key in new[] { "Supabase__Url", "Supabase__PublishableKey", "ConnectionStrings__SupabasePostgres" })
        {
            File.WriteAllLines(Path.Combine(contentRoot, ".env"), EnvFile("https://project.invalid").Split('\n')
                .Where(line => !line.StartsWith(key + "=")));
            using var incomplete = Configuration();
            Rejected(() => incomplete.AddLocalDotEnv(contentRoot), "missing " + key + " never falls back", key);
        }
        File.WriteAllText(Path.Combine(contentRoot, ".env"), EnvFile(""));
        using var blank = Configuration();
        Rejected(() => blank.AddLocalDotEnv(contentRoot), "empty required value never falls back", "Supabase__Url");

        File.WriteAllText(Path.Combine(contentRoot, ".env"), "INVALID_SECRET='never-print-this-password\n");
        try
        {
            using var invalid = Configuration();
            invalid.AddLocalDotEnv(contentRoot);
            throw new Exception("FAIL dotenv: malformed file was accepted");
        }
        catch (InvalidOperationException ex)
        {
            Check(ex.Message.Contains(".env") && !ex.ToString().Contains("never-print-this-password"),
                "malformed file fails without exposing credentials in exceptions");
        }

        File.WriteAllText(Path.Combine(contentRoot, ".env"), EnvFile("https://project.invalid") +
            "Storage__DataDirectory='" + Path.Combine(fixture, "data") + "'\n");
        const string testContentRoot = "ASPNETCORE_TEST_CONTENTROOT_LG_VAGAS";
        var previousContentRoot = Environment.GetEnvironmentVariable(testContentRoot);
        try
        {
            Environment.SetEnvironmentVariable(testContentRoot, contentRoot);
            using var factory = new WebApplicationFactory<LG_Vagas.Services.SupabaseAuth>()
                .WithWebHostBuilder(builder => builder.UseContentRoot(contentRoot).UseEnvironment("Production"));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
            });
            var activeConfig = factory.Services.GetRequiredService<IConfiguration>();
            Check(activeConfig["Supabase:Url"] == "https://project.invalid", "application starts with only fixture .env credentials");
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LG_Vagas.Data.PortalDbContext>();
            var efConnection = new Npgsql.NpgsqlConnectionStringBuilder(
                Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetConnectionString(context.Database));
            var configuredConnection = new Npgsql.NpgsqlConnectionStringBuilder(activeConfig.GetConnectionString("SupabasePostgres"));
            Check(efConnection.RootCertificate == configuredConnection.RootCertificate && efConnection.Host == configuredConnection.Host &&
                efConnection.Username == configuredConnection.Username && efConnection.Password == configuredConnection.Password,
                "EF and diagnostics share file credentials and the normalized certificate path");
            Check(client.GetAsync("/Account/Login").GetAwaiter().GetResult().StatusCode == System.Net.HttpStatusCode.OK,
                "login page responds without contacting remote services");
            Check(client.GetAsync("/.env").GetAwaiter().GetResult().StatusCode == System.Net.HttpStatusCode.NotFound,
                ".env is not served over HTTP");
        }
        finally { Environment.SetEnvironmentVariable(testContentRoot, previousContentRoot); }
        Console.WriteLine($"PASS: {checks} dotenv checks; synthetic fixture retained at {fixture}");
    }
}
