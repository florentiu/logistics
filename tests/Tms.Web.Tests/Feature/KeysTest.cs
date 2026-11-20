using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Tms.Shared;
using Tms.Web.Infrastructure.Keys;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Cheia aplicației (ca <c>APP_KEY</c>), cheile de criptare din bază și secretele firmei (în
/// PHP: <c>DbSecrets</c>; partea din pagina de Setări e în <c>InnoshipFlowTest</c>, cu Setările).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class KeysTest(TestDatabase database) : IAsyncLifetime
{
    private const string OtherAppKey = "base64:YWx0YS1jaGVpZS1hLWFwbGljYXRpZWktMzItb2N0ZXQ=";

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SecretsAreStoredEncryptedAndComeBack()
    {
        await using var app = new TmsApp();
        var secrets = Secrets(app);

        await secrets.SetAsync("innoship.curier", "cheie-secreta");
        await secrets.SetAsync("webhook.innoship", "token-webhook");

        Assert.Equal("cheie-secreta", await secrets.GetAsync("innoship.curier"));
        Assert.Equal("token-webhook", await secrets.GetAsync("webhook.innoship"));
        Assert.Null(await secrets.GetAsync("innoship.platforma"));

        var stored = await database.ValueAsync<string>("SELECT value FROM settings WHERE name = 'secrets'");
        Assert.StartsWith("""{"data":""", stored, StringComparison.Ordinal); // ca în Laravel
        Assert.DoesNotContain("cheie-secreta", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("innoship.curier", stored, StringComparison.Ordinal); // nici numele nu se văd

        await secrets.SetAsync("innoship.curier", null);
        await secrets.SetAsync("webhook.innoship", "");
        Assert.Null(await secrets.GetAsync("innoship.curier"));
        Assert.Null(await secrets.GetAsync("webhook.innoship"));
    }

    [Fact]
    public async Task TheEncryptionKeysAreInTheDatabaseEncryptedWithTheAppKey()
    {
        await using var app = new TmsApp();
        await Secrets(app).SetAsync("innoship.curier", "cheie-secreta");

        var keys = await database.RowsAsync("SELECT xml FROM data_protection_keys");
        Assert.Single(keys);
        var xml = keys[0]!["xml"]!.GetValue<string>();
        Assert.Contains(nameof(AppKeyXmlDecryptor), xml, StringComparison.Ordinal);
        Assert.DoesNotContain("<masterKey", xml, StringComparison.Ordinal); // cheia nu stă în clar
    }

    [Fact]
    public async Task AnotherInstanceWithTheSameAppKeyReadsTheSecretsAndKeepsTheSession()
    {
        await using var first = new TmsApp();
        await first.AddUsersAsync();
        await Secrets(first).SetAsync("innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var restarted = new TmsApp(); // aplicația repornită, sau a doua instanță
        using var same = browser.MovedTo(restarted);

        Assert.Equal("cheie-secreta", await Secrets(restarted).GetAsync("innoship.curier"));
        Assert.Equal("admin@example.com admin", await (await same.GetAsync("/test/whoami")).Content.ReadAsStringAsync());
        Assert.Equal(1, await database.ValueAsync<int>("SELECT count(*) FROM data_protection_keys")); // aceeași cheie
    }

    [Fact]
    public async Task AChangedAppKeyLosesTheSecretsAndTheSessionsLikeLaravel()
    {
        await using var first = new TmsApp();
        await first.AddUsersAsync();
        await Secrets(first).SetAsync("innoship.curier", "cheie-secreta");
        using var browser = first.Browser();
        await browser.LoginAsync("admin@example.com");

        await using var changed = new TmsApp(OtherAppKey);
        using var same = browser.MovedTo(changed);

        Assert.Null(await Secrets(changed).GetAsync("innoship.curier")); // trebuie pusă din nou
        Assert.StartsWith("/login", (await same.GetAsync("/test/whoami")).RedirectsTo, StringComparison.Ordinal);

        await Secrets(changed).SetAsync("innoship.curier", "cheie-noua");
        Assert.Equal("cheie-noua", await Secrets(changed).GetAsync("innoship.curier"));
    }

    [Fact]
    public async Task SecretsEncryptedByLaravelAreTreatedAsMissing()
    {
        // ce scria Laravel (Crypt::encryptString cu APP_KEY): .NET nu are cheia lui
        await database.ExecuteAsync(
            """INSERT INTO settings (name, value) VALUES ('secrets', '{"data":"eyJpdiI6IlZFZ3dkR0Z6ZEE9PSIsInZhbHVlIjoieCIsIm1hYyI6InkifQ=="}')""");
        await using var app = new TmsApp();

        Assert.Null(await Secrets(app).GetAsync("innoship.curier"));
        await Secrets(app).SetAsync("innoship.curier", "cheie-secreta");
        Assert.Equal("cheie-secreta", await Secrets(app).GetAsync("innoship.curier"));
    }

    [Fact]
    public async Task TheAppDoesNotStartWithoutAnAppKey()
    {
        await using var app = new TmsApp(appKey: null);

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.Equal("Lipsește cheia aplicației (Tms:AppKey). Generează una cu: dotnet Tms.Web.dll key:generate", error.Message);
    }

    [Fact]
    public async Task TheHealthCheckAnswersWithoutAnAccount()
    {
        await using var app = new TmsApp();
        using var client = app.CreateClient();

        var response = await client.GetAsync(new Uri("/up", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    private static ISecrets Secrets(TmsApp app) => app.Services.GetRequiredService<ISecrets>();
}
