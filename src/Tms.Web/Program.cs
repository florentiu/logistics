using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;
using Tms.Shared;
using Tms.Web.Accounts;
using Tms.Web.Infrastructure;
using Tms.Web.Infrastructure.Keys;
using Tms.Web.Modules;
using Tms.Web.Shell;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<TimeProvider>(new RomanianClock());
builder.Services.AddTmsDatabase();
builder.Services.AddTmsKeys();
builder.Services.AddTmsAccounts();
builder.Services.AddTmsModules();
builder.Services.AddTmsPages();
// tokenul CSRF: în formulare „_token”, de la JavaScript în antetul X-CSRF-TOKEN (ca în Laravel)
builder.Services.AddAntiforgery(options =>
{
    options.FormFieldName = "_token";
    options.HeaderName = "X-CSRF-TOKEN";
});
builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.Filters.Add<CsrfExpiredFilter>();
        options.Filters.Add<ConcurrentChangeFilter>(); // 409: altcineva a schimbat între timp același lucru
    })
    // JSON cu diacriticele lizibile, ca în Laravel (JSON_UNESCAPED_UNICODE)
    .AddJsonOptions(options => options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
builder.Services.AddHealthChecks();

var app = builder.Build();

// comenzile: rulează și ies (ca php artisan ...)
switch (args)
{
    case ["migrate"]:
        app.Services.GetRequiredService<Migrator>().Run();

        return;
    case ["key:generate"]: // ca php artisan key:generate --show: cheia se pune apoi în configurare (Tms__AppKey)
        Console.WriteLine(AppKey.Generate());

        return;
    case [CompanyModulesCommand.Name, .. var options]:
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Environment.ExitCode = await scope.ServiceProvider.GetRequiredService<CompanyModulesCommand>()
                .RunAsync(options, new ConsoleTerminal()).ConfigureAwait(false);
        }

        return;
    case [Tms.Web.Modules.Shipping.Infrastructure.TrackShipmentsCommand.Name]:
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Environment.ExitCode = await scope.ServiceProvider.GetRequiredService<Tms.Web.Modules.Shipping.Infrastructure.TrackShipmentsCommand>()
                .RunAsync(new ConsoleTerminal()).ConfigureAwait(false);
        }

        return;
    case [CreateUserCommand.Name, .. var options]:
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Environment.ExitCode = await scope.ServiceProvider.GetRequiredService<CreateUserCommand>()
                .RunAsync(options, new ConsoleTerminal()).ConfigureAwait(false);
        }

        return;
}

// fără cheia aplicației nu pornește: cookie-urile și secretele depind de ea
_ = app.Services.GetRequiredService<AppKey>();

app.UseTmsPages();
// după paginile de eroare: o eroare refăcută la /errors/... își caută din nou ruta
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// aplicația e pornită (ca /up din Laravel); nu verifică baza
app.MapHealthChecks("/up").AllowAnonymous();
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);
