using Microsoft.AspNetCore.Mvc;
using Tms.Shared;
using Tms.Web.Accounts;
using Tms.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<TimeProvider>(new RomanianClock());
builder.Services.AddTmsDatabase();
builder.Services.AddTmsAccounts();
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
});
builder.Services.AddHealthChecks();

var app = builder.Build();

// comenzile: rulează și ies (ca php artisan ...)
switch (args)
{
    case ["migrate"]:
        app.Services.GetRequiredService<Migrator>().Run();

        return;
    case [CreateUserCommand.Name, .. var options]:
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Environment.ExitCode = await scope.ServiceProvider.GetRequiredService<CreateUserCommand>()
                .RunAsync(options, new ConsoleTerminal()).ConfigureAwait(false);
        }

        return;
}

app.UseAuthentication();
app.UseAuthorization();

// aplicația e pornită (ca /up din Laravel); nu verifică baza
app.MapHealthChecks("/up").AllowAnonymous();
app.MapControllers();

await app.RunAsync().ConfigureAwait(false);
