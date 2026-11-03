var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient();
builder.Services.AddScoped<LG_Vagas.Services.SupabaseHealthService>();
builder.Services.AddScoped<LG_Vagas.Services.PostgresHealthService>();

var supabaseUrl = builder.Configuration["Supabase:Url"]
    ?? throw new InvalidOperationException(
        "A configuração Supabase:Url não foi encontrada.");

var supabaseKey = builder.Configuration["Supabase:PublishableKey"]
    ?? throw new InvalidOperationException(
        "A configuração Supabase:PublishableKey não foi encontrada.");

var postgresConnectionString = builder.Configuration
    .GetConnectionString("SupabasePostgres")
    ?? throw new InvalidOperationException(
        "A conexão ConnectionStrings:SupabasePostgres não foi encontrada.");

builder.Services.AddSingleton(
    Npgsql.NpgsqlDataSource.Create(postgresConnectionString));

builder.Services.AddSingleton(_ =>
    new Supabase.Client(
        supabaseUrl,
        supabaseKey,
        new Supabase.SupabaseOptions
        {
            AutoRefreshToken = true,
            AutoConnectRealtime = false
        }));

var app = builder.Build();

var supabase = app.Services.GetRequiredService<Supabase.Client>();
await supabase.InitializeAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
