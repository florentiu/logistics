using System.Net;
using Logistics.Web.Accounts;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// <c>GET /api/me</c>: cine e în cont, pentru aplicația React (numele, emailul, rolul și ce poate
/// schimba). Fără cont, 401: aplicația trimite atunci la login.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class MeApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheAppLearnsWhoIsSignedIn()
    {
        using var dispatcher = app.Browser();
        await dispatcher.LoginAsync(TestPeople.Dispatcher.Email!);
        var me = await dispatcher.JsonAsync(HttpMethod.Get, "/api/me");
        Assert.Equal(HttpStatusCode.OK, me.Status);
        Assert.Equal(TestPeople.Dispatcher.Name, me.Body!["name"]!.GetValue<string>());
        Assert.Equal(TestPeople.Dispatcher.Email, me.Body["email"]!.GetValue<string>());
        Assert.Equal("dispecer", me.Body["role"]!.GetValue<string>());
        Assert.Empty(me.Body["permissions"]!.AsArray());

        using var admin = app.Browser();
        await admin.LoginAsync(TestPeople.Admin.Email!);
        var adminMe = await admin.JsonAsync(HttpMethod.Get, "/api/me");
        Assert.Equal("admin", adminMe.Body!["role"]!.GetValue<string>());
        Assert.Equal([Permissions.ChangeSettings], adminMe.Body["permissions"]!.AsArray().Select(p => p!.GetValue<string>()));
    }

    [Fact]
    public async Task WithoutAnAccountTheAnswerIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/me")).Status);
    }
}
