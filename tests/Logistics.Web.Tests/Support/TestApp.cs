using Logistics.Shared;
using Logistics.Tests.Support;
using Logistics.Web.Accounts;
using Logistics.Web.Infrastructure;
using Logistics.Web.Infrastructure.Keys;
using Logistics.Web.Modules.Planning;
using Logistics.Web.Modules.Shipping.Infrastructure;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Aplicația pornită în memorie, pe baza de test, în mediul <c>Testing</c> (paginile de eroare
/// ale unei instalări), cu ceasul oprit la 18.11.2026, 17:00 (<see cref="Clock"/>). Câte una
/// pentru fiecare test: limita de încercări la login nu trece de la un test la altul. Cheile
/// Data Protection sunt criptate cu <see cref="TestCertificate.Path"/>, dacă testul nu dă alt
/// certificat (null: fără certificat). Are în plus <see cref="ProbeController"/>, doar pentru
/// teste. Alt mediu: <c>environment</c>; alte setări ale instalării: <c>settings</c>. Cu
/// <c>identityProvider</c>, se intră prin contul firmei, la furnizorul simulat (<see cref="FakeIdentityProvider"/>).
/// </summary>
public sealed class TestApp(
    string? certificate = "",
    DateTime? start = null,
    FakeHttp? http = null,
    int trackEveryMinutes = 0,
    string environment = "Testing",
    IReadOnlyDictionary<string, string>? settings = null,
    FakeIdentityProvider? identityProvider = null) : WebApplicationFactory<Program>
{

    /// <summary>Scriptul și stilul interfeței din <see cref="WebRoot"/>, ca după <c>npm run build</c>.</summary>
    public const string MainScript = "assets/main-test.js";

    public const string MainStyle = "assets/main-test.css";

    public const string ThemeStyle = "assets/theme-test.css";

    /// <summary>Fișierele aplicației (logo-ul), într-un folder doar al testului.</summary>
    public string Storage { get; } = Directory.CreateTempSubdirectory("logistics-test-").FullName;

    /// <summary><c>wwwroot</c>-ul aplicației, într-un folder doar al testului: interfața făcută de Vite (<see cref="Vite"/>), doar manifestul și stilul.</summary>
    public string WebRoot { get; } = ViteBuild();

    /// <summary>Ceasul aplicației (și al cookie-urilor); testul îl poate muta.</summary>
    /// <remarks>Pornește la 18.11.2026, 17:00, sau la ora dată (<c>start</c>, ora României); merge doar înainte.</remarks>
    public FakeTimeProvider Clock { get; } = TestClock.At(start ?? TestData.Now);

    /// <summary>Parola conturilor de test.</summary>
    public const string Password = "o-parola-de-test-lunga";

    /// <summary>Un administrator („Șef Test”) și un dispecer („Ana Test”).</summary>
    public async Task AddUsersAsync()
    {
        await AddUserAsync("admin@example.com", "Șef Test", User.Admin);
        await AddUserAsync("dispecer@example.com", "Ana Test", User.Dispatcher);
    }

    public async Task<User> AddUserAsync(string email, string name, string role, string password = Password)
    {
        await using var scope = Services.CreateAsyncScope();
        var user = new User(name, email, role);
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
        var folder = Directory.CreateTempSubdirectory("logistics-wwwroot-").FullName;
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
        File.WriteAllText(Path.Combine(folder, "build", ThemeStyle), ":root{--app-bg:#fff}");

        return folder;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{DatabaseServices.ConnectionName}", TestDatabase.ConnectionString);
        // serverul de rutare nu răspunde în teste: planul folosește distanțele estimate
        builder.UseSetting(PlanningModule.OsrmSetting, "http://127.0.0.1:9");
        builder.UseSetting(LogoFiles.StorageSetting, Storage);
        builder.UseWebRoot(WebRoot);
        // fără serverul Vite, chiar dacă mediul îl cere: interfața din manifest
        builder.UseSetting(Vite.DevServerSetting, "");
        if (certificate is not null)
        {
            builder.UseSetting(KeyCertificate.PathSetting, certificate.Length > 0 ? certificate : TestCertificate.Path);
            builder.UseSetting(KeyCertificate.PasswordSetting, TestCertificate.Password);
        }
        if (identityProvider is not null)
        {
            builder.UseSetting(SsoOptions.AuthoritySetting, identityProvider.Issuer);
            builder.UseSetting(SsoOptions.ClientIdSetting, FakeIdentityProvider.ClientId);
            builder.UseSetting(SsoOptions.ClientSecretSetting, FakeIdentityProvider.ClientSecret);
        }
        foreach (var (name, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(name, value);
        }
        // urmărirea periodică a expedierilor: oprită, dacă testul nu o cere
        builder.UseSetting(ShipmentTracking.Setting, trackEveryMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            if (http is not null)
            {
                services.Replace(ServiceDescriptor.Singleton<IHttpTransport>(http)); // integrările (Innoship), simulate
            }
            if (identityProvider is not null)
            {
                // furnizorul răspunde pe canalul din spate (descoperirea, cheile, tokenul), fără rețea
                services.Configure<OpenIdConnectOptions>(SsoOptions.Scheme, options => options.BackchannelHttpHandler = identityProvider);
            }
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
        });
    }
}
