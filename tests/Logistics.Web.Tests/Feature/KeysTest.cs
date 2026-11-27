using System.Net;
using System.Xml.Linq;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Keys;
using Logistics.Web.Tests.Support;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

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

        await SetSecretAsync(app, "innoship.curier", "cheie-secreta");
        await SetSecretAsync(app, "webhook.innoship", "token-webhook");

        Assert.Equal("cheie-secreta", await SecretAsync(app, "innoship.curier"));
        Assert.Equal("token-webhook", await SecretAsync(app, "webhook.innoship"));
        Assert.Null(await SecretAsync(app, "innoship.platforma"));

        var stored = await database.QueryAsync(db => db.Secrets.Where(s => s.Name == "innoship.curier").Select(s => s.Value).SingleAsync());
        Assert.DoesNotContain("cheie-secreta", stored, StringComparison.Ordinal);

        await SetSecretAsync(app, "innoship.curier", null);
        await SetSecretAsync(app, "webhook.innoship", "");
        Assert.Null(await SecretAsync(app, "innoship.curier"));
        Assert.Null(await SecretAsync(app, "webhook.innoship"));
        Assert.Equal(0, await database.QueryAsync(db => db.Secrets.CountAsync()));
    }

    [Fact]
    public async Task ASecretMovedToAnotherNameCannotBeRead()
    {
        await using var app = new TestApp();
        await SetSecretAsync(app, "innoship.curier", "cheie-secreta");
        await SetSecretAsync(app, "innoship.platforma", "alta-cheie");

        // valoarea protejată a altui secret, copiată sub numele acesta
        var moved = await database.QueryAsync(db => db.Secrets.Where(s => s.Name == "innoship.curier").Select(s => s.Value).SingleAsync());
        await database.ChangeAsync(db => db.Secrets.Where(s => s.Name == "innoship.platforma").ExecuteUpdateAsync(set => set.SetProperty(s => s.Value, moved)));

        Assert.Null(await SecretAsync(app, "innoship.platforma"));
    }

    [Fact]
    public async Task TheKeysAreInTheDatabaseEncryptedWithTheCertificate()
    {
        await using var app = new TestApp();
        await SetSecretAsync(app, "innoship.curier", "cheie-secreta");

        var xml = Assert.Single(await database.QueryAsync(db => db.DataProtectionKeys.Select(k => k.Xml).ToListAsync()));
        Assert.Contains("EncryptedXmlDecryptor", xml, StringComparison.Ordinal);
        Assert.Contains("<X509Certificate>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<masterKey", xml, StringComparison.Ordinal); // cheia nu stă în clar
    }

    [Fact]
    public async Task AnotherInstanceWithTheSameCertificateReadsTheSecretsAndKeepsTheSession()
    {
        await using var first = new TestApp();
        await first.AddUsersAsync();
        await SetSecretAsync(first, "innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var restarted = new TestApp(); // aplicația repornită, sau a doua instanță
        using var same = browser.MovedTo(restarted);

        Assert.Equal("cheie-secreta", await SecretAsync(restarted, "innoship.curier"));
        Assert.Equal("admin@example.com admin", await (await same.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
        Assert.Equal(1, await database.QueryAsync(db => db.DataProtectionKeys.CountAsync())); // aceeași cheie
    }

    [Fact]
    public async Task AnotherCertificateLosesTheSecretsAndTheSessions()
    {
        await using var first = new TestApp();
        await first.AddUsersAsync();
        await SetSecretAsync(first, "innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var changed = new TestApp(TestCertificate.OtherPath);
        using var same = browser.MovedTo(changed);

        Assert.Null(await SecretAsync(changed, "innoship.curier")); // trebuie pus din nou
        Assert.Equal(HttpStatusCode.Unauthorized, (await same.GetAsync("/test/whoami")).StatusCode); // sesiunea s-a pierdut

        await SetSecretAsync(changed, "innoship.curier", "cheie-noua");
        Assert.Equal("cheie-noua", await SecretAsync(changed, "innoship.curier"));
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

        // migrate pornește fără certificat, dar o comandă care are nevoie de chei nu le poate folosi
        var services = new ServiceCollection().AddLogging();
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
        await SetSecretAsync(app, "innoship.curier", "cheie-secreta");

        Assert.Equal("cheie-secreta", await SecretAsync(app, "innoship.curier"));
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

    /// <summary>Un secret citit ca într-o cerere a aplicației (cu scope-ul ei).</summary>
    private static async Task<string?> SecretAsync(TestApp app, string name)
    {
        await using var scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ISecrets>().GetAsync(name);
    }

    /// <summary>Un secret pus ca într-o cerere a aplicației (cu scope-ul ei).</summary>
    private static async Task SetSecretAsync(TestApp app, string name, string? value)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISecrets>().SetAsync(name, value);
    }
}
