using System.Net;
using System.Xml.Linq;
using Logistics.Shared;
using Logistics.Web.Infrastructure.Keys;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Cheile Data Protection (în bază, criptate cu certificatul instalării) și secretele firmei
/// (partea din pagina de Setări e în <c>InnoshipFlowTest</c>, cu Setările). Și verificările de
/// sănătate ale aplicației.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class KeysTest(TestDatabase database) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SecretsAreStoredProtectedAndComeBack()
    {
        await using var app = new TestApp();
        var secrets = Secrets(app);

        await secrets.SetAsync("innoship.curier", "cheie-secreta");
        await secrets.SetAsync("webhook.innoship", "token-webhook");

        Assert.Equal("cheie-secreta", await secrets.GetAsync("innoship.curier"));
        Assert.Equal("token-webhook", await secrets.GetAsync("webhook.innoship"));
        Assert.Null(await secrets.GetAsync("innoship.platforma"));

        var stored = await database.ValueAsync<string>("SELECT value FROM secrets WHERE name = 'innoship.curier'");
        Assert.DoesNotContain("cheie-secreta", stored, StringComparison.Ordinal);

        await secrets.SetAsync("innoship.curier", null);
        await secrets.SetAsync("webhook.innoship", "");
        Assert.Null(await secrets.GetAsync("innoship.curier"));
        Assert.Null(await secrets.GetAsync("webhook.innoship"));
        Assert.Equal(0, await database.ValueAsync<int>("SELECT count(*) FROM secrets"));
    }

    [Fact]
    public async Task ASecretMovedToAnotherNameCannotBeRead()
    {
        await using var app = new TestApp();
        await Secrets(app).SetAsync("innoship.curier", "cheie-secreta");
        await Secrets(app).SetAsync("innoship.platforma", "alta-cheie");

        await database.ExecuteAsync("UPDATE secrets SET value = (SELECT value FROM secrets WHERE name = 'innoship.curier') WHERE name = 'innoship.platforma'");

        Assert.Null(await Secrets(app).GetAsync("innoship.platforma"));
    }

    [Fact]
    public async Task TheKeysAreInTheDatabaseEncryptedWithTheCertificate()
    {
        await using var app = new TestApp();
        await Secrets(app).SetAsync("innoship.curier", "cheie-secreta");

        var keys = await database.RowsAsync("SELECT xml FROM data_protection_keys");
        Assert.Single(keys);
        var xml = keys[0]!["xml"]!.GetValue<string>();
        Assert.Contains("EncryptedXmlDecryptor", xml, StringComparison.Ordinal);
        Assert.Contains("<X509Certificate>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<masterKey", xml, StringComparison.Ordinal); // cheia nu stă în clar
    }

    [Fact]
    public async Task AnotherInstanceWithTheSameCertificateReadsTheSecretsAndKeepsTheSession()
    {
        await using var first = new TestApp();
        await first.AddUsersAsync();
        await Secrets(first).SetAsync("innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var restarted = new TestApp(); // aplicația repornită, sau a doua instanță
        using var same = browser.MovedTo(restarted);

        Assert.Equal("cheie-secreta", await Secrets(restarted).GetAsync("innoship.curier"));
        Assert.Equal("admin@example.com admin", await (await same.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM data_protection_keys")); // aceeași cheie
    }

    [Fact]
    public async Task AnotherCertificateLosesTheSecretsAndTheSessions()
    {
        await using var first = new TestApp();
        await first.AddUsersAsync();
        await Secrets(first).SetAsync("innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var changed = new TestApp(TestCertificate.OtherPath);
        using var same = browser.MovedTo(changed);

        Assert.Null(await Secrets(changed).GetAsync("innoship.curier")); // trebuie pus din nou
        Assert.StartsWith("/login", (await same.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);

        await Secrets(changed).SetAsync("innoship.curier", "cheie-noua");
        Assert.Equal("cheie-noua", await Secrets(changed).GetAsync("innoship.curier"));
    }

    [Fact]
    public async Task OutsideDevelopmentTheAppDoesNotStartWithoutACertificate()
    {
        await using var app = new TestApp(certificate: null);

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.StartsWith($"Lipsește certificatul cu care se criptează cheile aplicației ({KeyCertificate.PathSetting}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACommandStartsWithoutACertificateButCannotUseTheKeys()
    {
        var configuration = new ConfigurationBuilder().Build();
        var production = new HostingEnvironment { EnvironmentName = Environments.Production };
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddKeys(configuration, production)); // aplicația web: nu

        // o comandă (migrate, users create): pornește; doar o cheie nouă ar trebui criptată, și asta e refuzată
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(NpgsqlDataSource.Create(TestDatabase.ConnectionString));
        services.AddKeys(configuration, production, command: true);
        using var provider = services.BuildServiceProvider();
        var encryptor = provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor!;

        var refused = Assert.Throws<InvalidOperationException>(() => encryptor.Encrypt(new XElement("key")));
        Assert.StartsWith($"Lipsește certificatul cu care se criptează cheile aplicației ({KeyCertificate.PathSetting}", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InDevelopmentTheAppStartsWithoutACertificate()
    {
        await using var app = new TestApp(certificate: null, environment: "Development");
        await Secrets(app).SetAsync("innoship.curier", "cheie-secreta");

        Assert.Equal("cheie-secreta", await Secrets(app).GetAsync("innoship.curier"));
    }

    [Fact]
    public async Task TheHealthChecksAnswerWithoutAnAccount()
    {
        await using var app = new TestApp();
        using var client = app.CreateClient();

        foreach (var path in new[] { "/health/live", "/health/ready" })
        {
            var response = await client.GetAsync(new Uri(path, UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task WithoutTheDatabaseTheAppIsAliveButNotReady()
    {
        await using var app = new TestApp(settings: new Dictionary<string, string> { ["ConnectionStrings:Logistics"] = "Host=127.0.0.1;Port=9;Database=logistics;Username=logistics;Timeout=1" });
        using var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/health/live", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(new Uri("/health/ready", UriKind.Relative))).StatusCode);
    }

    private static ISecrets Secrets(TestApp app) => app.Services.GetRequiredService<ISecrets>();
}
