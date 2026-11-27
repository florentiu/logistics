using System.Net;
using System.Text.Json.Nodes;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// <c>GET /api/status</c>: ce arată bara de status a aplicației React, din planul de azi, la fel ca
/// <c>/api/plan</c>: ora limită și sfârșitul planificării, confirmarea, comenzile neplanificate și dacă
/// distanțele sunt estimate (rutarea nu răspunde).
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class StatusApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheStatusIsThePlanOfToday()
    {
        using var browser = app.Browser();
        await browser.LoginAsync(TestPeople.Dispatcher.Email!);

        var plan = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!;
        var status = (await browser.JsonAsync(HttpMethod.Get, "/api/status")).Body!;
        Assert.Equal(plan["settings"]!["cutoff"]!.GetValue<string>(), status["cutoff"]!.GetValue<string>());
        Assert.Equal(plan["settings"]!["planningEnd"]!.GetValue<string>(), status["planningEnd"]!.GetValue<string>());
        Assert.Null(status["confirmedAt"]);
        var unplanned = plan["totals"]!["neplanificat"]!["count"]!.GetValue<int>();
        Assert.True(unplanned > 0);
        Assert.Equal(unplanned, status["unplanned"]!.GetValue<int>());
        Assert.True(status["distancesEstimated"]!.GetValue<bool>()); // fără serverul de rutare, în teste

        // planul confirmat: ora confirmării, nimic neplanificat
        var open = plan["orders"]!.AsArray().Where(o => o!["method"]!.GetValue<string>() == "neplanificat").Select(o => (JsonNode?)o!["id"]!.GetValue<string>());
        await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray([.. open]), ["target"] = "curier" });
        var confirmedAt = (await browser.JsonAsync(HttpMethod.Post, "/api/plan/confirm")).Body!["confirmedAt"]!.GetValue<DateTimeOffset>();
        var confirmed = (await browser.JsonAsync(HttpMethod.Get, "/api/status")).Body!;
        Assert.Equal(confirmedAt, confirmed["confirmedAt"]!.GetValue<DateTimeOffset>());
        Assert.Equal(0, confirmed["unplanned"]!.GetValue<int>());
    }

    [Fact]
    public async Task WithoutAnAccountTheAnswerIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/status")).Status);
    }
}
