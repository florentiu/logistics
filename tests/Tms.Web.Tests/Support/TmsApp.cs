using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Tms.Shared;
using Tms.Tests.Support;
using Tms.Web.Accounts;
using Tms.Web.Http.Controllers;
using Tms.Web.Infrastructure;
using Tms.Web.Infrastructure.Keys;
using Tms.Web.Modules.Planning;
using Tms.Web.Modules.Shipping.Infrastructure;

namespace Tms.Web.Tests.Support;

/// <summary>
/// Aplicația pornită în memorie, pe baza de test (în PHP: testele cu cereri HTTP,
/// <c>TenantFeatureTestCase</c>), cu ceasul oprit la 18.11.2026, 17:00 (<see cref="Clock"/>).
/// Câte una pentru fiecare test: limita de încercări la login nu trece de la un test la altul.
/// Cheia aplicației e <see cref="TestAppKey"/>, dacă testul nu dă alta (null: fără cheie). Are
/// în plus <see cref="ProbeController"/>, doar pentru teste. Excepțiile ajung în test, dacă
/// testul nu cere paginile de eroare ale unei instalări (<c>debug: false</c>). Alte setări ale
/// instalării: <c>settings</c>.
/// </summary>
public sealed class TmsApp(
    string? appKey = TmsApp.TestAppKey,
    DateTime? start = null,
    FakeHttp? http = null,
    int trackEveryMinutes = 0,
    bool debug = true,
    IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    /// <summary>Cheia aplicației în teste (aceeași pentru toate instanțele, ca la o instalare).</summary>
    public const string TestAppKey = "base64:dGVzdGUtdG1zLWNoZWllLWRlLTMyLWRlLW9jdGV0aSE=";

    /// <summary>Scriptul și stilul interfeței din <see cref="WebRoot"/>, ca după <c>npm run build</c>.</summary>
    public const string MainScript = "assets/main-test.js";

    public const string MainStyle = "assets/main-test.css";

    public const string ThemeStyle = "assets/theme-test.css";

    /// <summary>Fișierele aplicației (logo-ul), într-un folder doar al testului.</summary>
    public string Storage { get; } = Directory.CreateTempSubdirectory("tms-test-").FullName;

    /// <summary><c>wwwroot</c>-ul aplicației, într-un folder doar al testului: interfața făcută de Vite (<see cref="Vite"/>), doar manifestul și stilul.</summary>
    public string WebRoot { get; } = ViteBuild();

    /// <summary>Ceasul aplicației (și al cookie-urilor); testul îl poate muta.</summary>
    /// <remarks>Pornește la 18.11.2026, 17:00, sau la ora dată (<c>start</c>, ora României); merge doar înainte.</remarks>
    public FakeTimeProvider Clock { get; } = TestClock.At(start ?? TestData.Now);

    /// <summary>Parola conturilor de test, ca în PHP.</summary>
    public const string Password = "o-parola-de-test-lunga";

    /// <summary>Un administrator („Șef Test”) și un dispecer („Ana Test”), ca în PHP.</summary>
    public async Task AddUsersAsync()
    {
        await AddUserAsync("admin@example.com", "Șef Test", User.Admin);
        await AddUserAsync("dispecer@example.com", "Ana Test", User.Dispatcher);
    }

    public async Task<User> AddUserAsync(string email, string name, string role, string password = Password)
    {
        await using var scope = Services.CreateAsyncScope();
        var user = new User { Email = email, Name = name, Role = role };
        var created = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().CreateAsync(user, password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));

        return user;
    }

    public TestBrowser Browser() => new(this);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (var folder in new[] { Storage, WebRoot })
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static string ViteBuild()
    {
        var folder = Directory.CreateTempSubdirectory("tms-wwwroot-").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "build", "assets"));
        File.WriteAllText(
            Path.Combine(folder, "build", "manifest.json"),
            $$$"""
                {
                  "{{{Vite.Entry}}}": {"file": "{{{MainScript}}}", "isEntry": true, "css": ["{{{MainStyle}}}"]},
                  "{{{Vite.ThemeEntry}}}": {"file": "{{{ThemeStyle}}}", "isEntry": true}
                }
                """);
        File.WriteAllText(Path.Combine(folder, "build", MainStyle), ".app{display:grid}");
        File.WriteAllText(Path.Combine(folder, "build", ThemeStyle), ":root{--tms-bg:#fff}");

        return folder;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{DatabaseServices.ConnectionName}", TestDatabase.ConnectionString);
        // serverul de rutare nu răspunde în teste (ca în PHP): planul folosește distanțele estimate
        builder.UseSetting(PlanningModule.OsrmSetting, "http://127.0.0.1:9");
        builder.UseSetting(LogoFiles.StorageSetting, Storage);
        builder.UseWebRoot(WebRoot);
        builder.UseSetting(ErrorPage.DebugSetting, debug ? "true" : "false");
        foreach (var (name, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(name, value);
        }
        // urmărirea periodică a expedierilor: oprită, dacă testul nu o cere
        builder.UseSetting(ShipmentTracking.Setting, trackEveryMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (appKey is not null)
        {
            builder.UseSetting(AppKey.Setting, appKey);
        }
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            if (http is not null)
            {
                services.Replace(ServiceDescriptor.Singleton<IHttpTransport>(http)); // integrările (Innoship), simulate
            }
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
        });
    }
}
