using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MyArchitecture.Api.Endpoints;
using MyArchitecture.Application.Accounts;
using MyArchitecture.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
// Начальные учётные записи. В файле пароли, поэтому в git он не попадает; образец — seed.example.json.
builder.Configuration.AddJsonFile("seed.json", optional: true);

builder.Services.AddMyArchitecture(builder.Configuration.GetConnectionString("Projects") ?? "Data Source=myarchitecture.db");
builder.Services.AddProblemDetails();
builder.Services.AddSessions();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddRateLimiter(o =>
{
    // Перебор паролей: не больше десяти попыток в минуту с одного адреса.
    o.AddPolicy(AccountEndpoints.LoginLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.OnRejected = (context, _) => new ValueTask(Session.Fail(context.HttpContext, 429, "Слишком много попыток. Подождите минуту и попробуйте снова."));
});

var app = builder.Build();
await app.Services.PrepareDatabaseAsync();
await using (var scope = app.Services.CreateAsyncScope())
{
    var seeds = app.Configuration.GetSection("SeedUsers").Get<SeedUser[]>() ?? [];
    foreach (var email in await scope.ServiceProvider.GetRequiredService<AccountSeeder>().SeedAsync(seeds, CancellationToken.None))
        app.Logger.LogInformation("Создана начальная учётная запись {Email}", email);
}

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapProjects();
app.MapAccounts();
app.MapAdmin();
app.Map("/api/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
app.Run();
