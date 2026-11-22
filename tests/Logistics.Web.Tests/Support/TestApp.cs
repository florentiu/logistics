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
/// ale unei instalări), cu ceasul oprit la 18.11.2026, 17:00 (<see cref="Clock"/>). Cheile
/// Data Protection sunt criptate cu <see cref="TestCertificate.Path"/>, dacă testul nu dă alt
/// certificat (null: fără certificat). Se intră prin contul firmei, la furnizorul simulat
/// <see cref="IdentityProvider"/> (altul: <c>identityProvider</c>). Are în plus
/// <see cref="ProbeController"/>, doar pentru teste. Alt mediu: <c>environment</c>; alte setări
/// ale instalării: <c>settings</c>.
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
    // furnizorul făcut aici (nu dat de test) se închide odată cu aplicația
    private readonly FakeIdentityProvider? ownProvider = identityProvider is null ? new FakeIdentityProvider() : null;

    /// <summary>Furnizorul de identitate al firmei, simulat: singurul drum în aplicație.</summary>
    public FakeIdentityProvider IdentityProvider => identityProvider ?? ownProvider!;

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

    /// <summary>
    /// Conturile oamenilor din <see cref="TestPeople"/>, cu identitățile lor la furnizor.
    /// Administratorul are id 1, iar dispecerul id 2.
    /// </summary>
    public async Task AddUsersAsync()
    {
        foreach (var person in new[] { TestPeople.Admin, TestPeople.Dispatcher })
        {
            await AddUserAsync(person.Email!, person.Name!, person.Roles[0], person.Subject);
        }
    }

    /// <summary>Un cont de test, cu legătură la furnizor când se dă subiectul.</summary>
    public async Task<User> AddUserAsync(string email, string name, string role, string? subject = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = new User(name, email, role);
        var created = await users.CreateAsync(user);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));
        if (subject is not null)
        {
            var login = new UserLoginInfo(IdentityProvider.Issuer, subject, SsoSignIn.ProviderDisplayName);
            var linked = await users.AddLoginAsync(user, login);
            Assert.True(linked.Succeeded, string.Join(" ", linked.Errors.Select(e => e.Description)));
        }

        return user;
    }

    public TestBrowser Browser() => new(this);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        ownProvider?.Dispose();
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
        builder.UseSetting(SsoOptions.AuthoritySetting, IdentityProvider.Issuer);
        builder.UseSetting(SsoOptions.ClientIdSetting, FakeIdentityProvider.ClientId);
        builder.UseSetting(SsoOptions.ClientSecretSetting, FakeIdentityProvider.ClientSecret);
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
            // furnizorul răspunde pe canalul din spate (descoperirea, cheile, tokenul), fără rețea
            services.Configure<OpenIdConnectOptions>(SsoOptions.Scheme, options => options.BackchannelHttpHandler = IdentityProvider);
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
        });
    }
}
