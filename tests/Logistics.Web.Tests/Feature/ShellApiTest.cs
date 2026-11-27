using System.Net;
using Logistics.Domain.Settings;
using Logistics.Web.Shell;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Ce îi trebuie ferestrei aplicației React de la server: numele firmei și versiunea
/// (<c>GET /api/app</c>) și tokenul antiforgery pentru cererile care schimbă ceva, de exemplu ieșirea
/// (<c>GET /api/antiforgery</c>).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ShellApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new(settings: new Dictionary<string, string> { [PageFrames.VersionSetting] = "2.3" });

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheAppTellsTheCompanyAndTheVersion()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<SettingsStore>();
            await store.SaveAsync((await store.LoadAsync()) with { Company = new Company(Name: "Firma Test SRL") });
        }
        using var browser = app.Browser();
        await browser.LoginAsync(TestPeople.Dispatcher.Email!);

        var about = await browser.JsonAsync(HttpMethod.Get, "/api/app");
        Assert.Equal(HttpStatusCode.OK, about.Status);
        Assert.Equal(("Firma Test SRL", "2.3"), (about.Body!["company"]!.GetValue<string>(), about.Body["version"]!.GetValue<string>()));
    }

    [Fact]
    public async Task TheTokenLetsTheAppSignOut()
    {
        using var browser = app.Browser();
        await browser.LoginAsync(TestPeople.Dispatcher.Email!);

        var antiforgery = (await browser.JsonAsync(HttpMethod.Get, "/api/antiforgery")).Body!;
        Assert.Equal(("__RequestVerificationToken", "RequestVerificationToken"), (antiforgery["formFieldName"]!.GetValue<string>(), antiforgery["headerName"]!.GetValue<string>()));

        // fără token, ieșirea e refuzată; cu tokenul dat, merge la furnizor
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/logout", withToken: false)).StatusCode);
        var form = new Dictionary<string, string> { [antiforgery["formFieldName"]!.GetValue<string>()] = antiforgery["token"]!.GetValue<string>() };
        var signedOut = await browser.PostAsync("/logout", form, withToken: false);
        Assert.StartsWith(app.IdentityProvider.LogoutEndpoint, signedOut.Headers.Location!.AbsoluteUri, StringComparison.Ordinal);
        Assert.False(browser.IsSignedIn);
    }

    [Fact]
    public async Task WithoutAnAccountTheAnswerIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/app")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/antiforgery")).Status);
    }
}
