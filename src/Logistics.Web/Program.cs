using System.Text.Json.Serialization;
using Logistics.Domain;
using Logistics.Domain.Shared;
using Logistics.Infrastructure;
using Logistics.Web;
using Logistics.Web.Accounts;
using Logistics.Web.Commands;
using Logistics.Web.Http;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

// o comandă din terminal (InstallationCommands): argumentele ei nu sunt configurarea aplicației
var command = InstallationCommands.Handles(args);
var builder = WebApplication.CreateBuilder(command ? Array.Empty<string>() : args);

builder.Services.AddSingleton<TimeProvider>(new RomanianClock());
builder.Services.AddDomain();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment, command);
builder.Services.AddAccounts(builder.Configuration, command);
builder.Services.AddWeb();
builder.Services.AddPages();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<ConcurrentChangeFilter>(); // 409: altcineva a schimbat între timp același lucru
});
// erorile API-ului: application/problem+json (RFC 9457)
builder.Services.AddProblemDetails();
// contractul API-ului (/openapi/v1.json, doar /api/*), din care aplicația React își face tipurile;
// numerele sunt numere în contract (implicit, .NET le descrie „număr sau text”)
builder.Services.AddOpenApi(options => options.ShouldInclude = api => HttpRequests.IsApi("/" + api.RelativePath));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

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

// /health/live: aplicația răspunde; /health/ready: și baza de date răspunde (verificarea e în AddInfrastructure)
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(InfrastructureServices.DatabaseReady) }).AllowAnonymous();
app.MapControllers();
app.MapOpenApi();

await app.RunAsync().ConfigureAwait(false);
