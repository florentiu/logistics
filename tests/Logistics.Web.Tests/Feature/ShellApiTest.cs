using System.Net;
using Logistics.Domain.Settings;
using Logistics.Web.Shell;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Ce îi trebuie ferestrei aplicației React de la API: numele firmei și versiunea (<c>GET /api/app</c>);
/// ieșirea din fereastră e în <see cref="FrontendTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ShellApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new(settings: new Dictionary<string, string> { [AppApiController.VersionSetting] = "2.3" });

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
    public async Task WithoutAnAccountTheAnswerIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/app")).Status);
    }
}
