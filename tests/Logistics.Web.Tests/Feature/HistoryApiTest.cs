using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// <c>GET /api/history</c>: istoricul pentru aplicația React, ca pagina Istoric: acțiunile zilei,
/// cele mai noi întâi, câte 50 pe pagină, cu căutarea după referință și tipul acțiunii; textul
/// fiecărei acțiuni îl face serverul.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class HistoryApiTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task TheDayIsReadNewestFirstWithItsFilters()
    {
        await RecordAsync(HistoryAction.ContainerAdded, "MRSU6859427");
        await RecordAsync(HistoryAction.LocationBlocked, "A-01-1", new JsonObject { ["reason"] = "Inventar" });
        await RecordAsync(HistoryAction.ArrivalDeparted, "AVZ-1", new JsonObject { ["plate"] = "B 01 ABC" });
        using var browser = app.Browser();
        await browser.LoginAsync(TestPeople.Dispatcher.Email!);

        var day = (await browser.JsonAsync(HttpMethod.Get, "/api/history")).Body!;
        Assert.Equal("2026-11-18", day["date"]!.GetValue<string>()); // fără zi: azi
        Assert.Equal((3, 1, 50), (day["total"]!.GetValue<int>(), day["page"]!.GetValue<int>(), day["perPage"]!.GetValue<int>()));
        Assert.Equal(["AVZ-1", "A-01-1", "MRSU6859427"], Subjects(day));
        var newest = day["entries"]![0]!;
        Assert.Equal("arrival.departed", newest["action"]!.GetValue<string>());
        Assert.Equal("Camion plecat", newest["actionTitle"]!.GetValue<string>());
        Assert.Equal("Sistem", newest["actor"]!.GetValue<string>());
        Assert.Equal("B 01 ABC", newest["description"]!.GetValue<string>());
        Assert.Equal(new DateTimeOffset(2026, 11, 18, 17, 2, 0, TimeSpan.FromHours(2)), newest["at"]!.GetValue<DateTimeOffset>());

        // filtrele: tipurile de acțiune, după nume; referința; tipul
        var actions = day["actions"]!.AsArray();
        Assert.Equal(Enum.GetValues<HistoryAction>().Length, actions.Count);
        Assert.Contains(actions, a => a!["value"]!.GetValue<string>() == "location.blocked" && a["title"]!.GetValue<string>() == "Locație blocată");
        Assert.Equal(["A-01-1"], Subjects((await browser.JsonAsync(HttpMethod.Get, "/api/history?q=a-01")).Body!));
        Assert.Equal(["MRSU6859427"], Subjects((await browser.JsonAsync(HttpMethod.Get, "/api/history?action=container.added")).Body!));

        // altă zi; o pagină de după ultima dă ultima pagină
        var other = (await browser.JsonAsync(HttpMethod.Get, "/api/history?date=2026-11-17")).Body!;
        Assert.Equal(("2026-11-17", 0), (other["date"]!.GetValue<string>(), other["total"]!.GetValue<int>()));
        var beyond = (await browser.JsonAsync(HttpMethod.Get, "/api/history?page=9")).Body!;
        Assert.Equal((1, 3), (beyond["page"]!.GetValue<int>(), beyond["entries"]!.AsArray().Count));
    }

    [Fact]
    public async Task WithoutAnAccountTheAnswerIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/history")).Status);
    }

    // o acțiune, la un minut după cea dinainte (ceasul aplicației), pe numele „Sistem”
    private async Task RecordAsync(HistoryAction action, string subject, JsonObject? details = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<HistoryLog>().RecordAsync(action, subject, details, TestContext.Current.CancellationToken);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
    }

    private static string[] Subjects(JsonNode page) => [.. page["entries"]!.AsArray().Select(e => e!["subject"]!.GetValue<string>())];
}
