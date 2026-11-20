using Tms.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString(DatabaseServices.ConnectionName)
    ?? throw new InvalidOperationException($"Lipsește șirul de conexiune la baza de date (ConnectionStrings:{DatabaseServices.ConnectionName}).");
builder.Services.AddTmsDatabase(connectionString);
builder.Services.AddHealthChecks();

var app = builder.Build();

// dotnet Tms.Web.dll migrate: schema bazei, apoi ieșire (ca php artisan migrate)
if (args is ["migrate"])
{
    app.Services.GetRequiredService<Migrator>().Run();

    return;
}

// aplicația e pornită (ca /up din Laravel); nu verifică baza
app.MapHealthChecks("/up");

await app.RunAsync().ConfigureAwait(false);
