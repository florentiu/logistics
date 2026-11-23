using Logistics.Host.Accounts;
using Logistics.Host.Infrastructure;
using Logistics.Host.Infrastructure.Keys;
using Logistics.Host.Modules;
using Logistics.Host.Shell;
using Logistics.Kernel;
using Logistics.Platform.Modules;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

// o comandă din terminal (InstallationCommands): argumentele ei nu sunt configurarea aplicației
var command = InstallationCommands.Handles(args);
var builder = WebApplication.CreateBuilder(command ? Array.Empty<string>() : args);

builder.Services.AddSingleton<TimeProvider>(new RomanianClock());
builder.Services.AddDatabase();
if (!command)
{
    builder.Services.AddDbContext<AccountsDbContext>((provider, options) =>
        options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()));
}
builder.Services.AddKeys(builder.Configuration, builder.Environment, command);
builder.Services.AddAccounts(builder.Configuration, command);
builder.Services.AddModules(InstalledModules.All());
builder.Services.AddScoped<CompanyModulesCommand>();
builder.Services.AddPages();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<ConcurrentChangeFilter>(); // 409: altcineva a schimbat între timp același lucru
});
// erorile API-ului: application/problem+json (RFC 9457)
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddNpgSql(tags: [HealthEndpoints.Ready]);

var app = builder.Build();

if (command)
{
    Environment.ExitCode = await InstallationCommands.RunAsync(app.Services, args, new ConsoleTerminal()).ConfigureAwait(false);

    return;
}

app.UsePages();
// după paginile de eroare: o eroare refăcută la /errors/... își caută din nou ruta
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// /health/live: aplicația răspunde; /health/ready: și baza de date răspunde
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthEndpoints.Ready) }).AllowAnonymous();
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);

internal static class HealthEndpoints
{
    /// <summary>Verificările care trebuie să treacă pentru <c>/health/ready</c> (baza de date).</summary>
    public const string Ready = "ready";
}
