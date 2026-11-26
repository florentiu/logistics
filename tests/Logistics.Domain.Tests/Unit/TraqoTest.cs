using System.Text.Json.Nodes;
using Logistics.Domain.Containers;
using Logistics.Domain.Geo;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Containers.Traqo;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using K = Logistics.Domain.Containers.ContainerEventKind;

namespace Logistics.Tests.Unit;

/// <summary>
/// Adaptorul Traqo pe un server simulat: cererea are forma din documentația lor, răspunsul devine
/// forma aplicației (orele în ora României), iar fiecare eroare documentată devine răspunsul ei.
/// Răspunsul de test (<c>tests/Support/fixtures/containers/traqo-container.json</c>) urmează
/// exemplul din OpenAPI-ul Traqo; se înlocuiește cu unul înregistrat din contul firmei.
/// </summary>
public sealed class TraqoTest
{
    private static readonly ContainerNumber Number = ContainerNumber.Parse("MRSU6859427");

    private readonly FakeHttp http = new();
    private readonly InMemorySecrets secrets = new();
    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider clock = TestClock.At(new DateTime(2026, 11, 18, 17, 0, 0));

    public TraqoTest() => secrets.SetAsync("containers.traqo.apiKey", "cheie-traqo").GetAwaiter().GetResult();

    [Fact]
    public async Task TheContainerComesBackInTheAppsShape()
    {
        http.On("GET", "/container/MRSU6859427", 200, JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "containers", "traqo-container.json"))));

        var answer = await Source().TrackAsync(Number);

        var sent = http.Requests.Single();
        Assert.Equal(("GET", "https://api.test/v1/container/MRSU6859427"), (sent.Method, sent.Url));
        Assert.Equal(new Dictionary<string, string> { ["Authorization"] = "Bearer cheie-traqo", ["Accept"] = "application/json" }, sent.Headers);

        Assert.Equal((SourceResult.Found, At(2026, 11, 19, 4, 0)), (answer.Result, answer.AskAgainAt)); // next_refresh_eligible_at
        var track = answer.Track!;
        Assert.Equal(new ShippingLine("MAEU", "Maersk"), track.Line);
        Assert.Equal((new Port("INMUN", "Mundra", new Point(22.839, 69.727)), new Port("ROCND", "Constanta", new Point(44.17, 28.65))), (track.Origin, track.Destination));
        Assert.Equal(new Point(37.94, 23.64), track.Events.First(e => e.Port?.Code == "GRPIR").Port!.Location); // din locations_table
        Assert.Equal((At(2026, 12, 2, 8, 0), (DateTimeOffset?)null), (track.Eta, track.Ata));
        Assert.Equal(
            [
                (At(2026, 10, 20, 6, 45), K.GateIn, true, "INMUN", null, null, "Gate in full"),
                (At(2026, 10, 22, 9, 30), K.Loaded, true, "INMUN", "ONE APUS/9496631", "612W", "Loaded on vessel"),
                (At(2026, 10, 23, 13, 0), K.Departed, true, "INMUN", "ONE APUS/9496631", "612W", "Vessel departure from first POL"),
                (At(2026, 11, 10, 6, 0), K.Arrived, true, "GRPIR", "ONE APUS/9496631", "612W", "Vessel arrival at transshipment port"),
                (At(2026, 11, 11, 10, 0), K.Discharged, true, "GRPIR", "ONE APUS/9496631", "612W", "Discharged at transshipment port"),
                (At(2026, 11, 12, 9, 0), K.Other, true, "GRPIR", null, null, "Customs inspection"), // fără fus: ora scrisă, ca oră a României
                (At(2026, 11, 16, 14, 0), K.Loaded, true, "GRPIR", "CONTSHIP ART/9227314", "647N", "Loaded at transshipment port"), // is_actual „1”
                (At(2026, 11, 17, 11, 0), K.Departed, true, "GRPIR", "CONTSHIP ART/9227314", "647N", "Vessel departure from transshipment port"), // is_actual true
                (At(2026, 12, 2, 8, 0), K.Arrived, false, "ROCND", "CONTSHIP ART/9227314", "647N", "Vessel arrival at final POD"),
                (At(2026, 12, 2, 16, 0), K.Discharged, false, "ROCND", "CONTSHIP ART/9227314", "647N", "Discharged at final POD"), // fusul portului
            ],
            track.Events.Select(e => (e.At, e.Kind, e.Actual, e.Port?.Code, e.Vessel is { } v ? $"{v.Name}/{v.Imo}" : null, e.Voyage, e.Description)));

        // și drumul aplicației, din forma ei
        var container = TrackedContainer.New(Number, "Ana", clock.GetLocalNow()).Answered(answer, "traqo", clock.GetLocalNow());
        var journey = ContainerJourney.Of(container, track.Events, clock.GetLocalNow());
        Assert.Equal((ContainerStatus.AtSea, "Pe mare cu CONTSHIP ART, plecat din Piraeus"), (journey.Status, journey.Text));
        Assert.Equal(["Mundra", "Piraeus", "Constanta"], journey.Stops.Select(s => s.Port!.Name));
    }

    [Fact]
    public async Task EveryDocumentedRefusalBecomesItsAnswer()
    {
        await Refused(401, """{"statusCode": 401, "statusMessage": "Unauthorized"}""", SourceResult.NoAccess, "Traqo: cheia API nu e primită. Pune-o din nou în Containere → Surse.");
        await Refused(403, """{"statusCode": 403, "statusMessage": "Forbidden"}""", SourceResult.NoAccess, "Traqo: în contul Traqo nu e pornit „Developer mode” (pagina Developer).");
        await Refused(402, """{"statusCode": 402, "statusMessage": "Payment Required", "data": {"error": "shipment_limit_reached", "manageUrl": "https://traqocontainer.com/dashboard/billing"}}""", SourceResult.LimitReached, "Traqo: s-a terminat cota de containere noi a contului.");
        await Refused(402, """{"statusCode": 402, "statusMessage": "Payment Required", "data": {"error": "payment_overdue"}}""", SourceResult.LimitReached, "Traqo: plata contului e restantă.");
        await Refused(404, """{"statusCode": 404, "statusMessage": "Not Found", "data": {"error": "not_found", "tried": ["(auto)"], "discovery": "queued"}}""", SourceResult.Pending, "Traqo îl caută încă la linii; datele vin mai târziu.");
        await Refused(404, """{"statusCode": 404, "statusMessage": "Not Found", "data": {"error": "not_found", "tried": ["(auto)"], "discovery": "exhausted"}}""", SourceResult.NotFound, "Traqo nu-l găsește la nicio linie.");
        await Refused(202, """{"success": true, "shipment_id": "SHP-1042", "status": "pending", "reason": "carrier_unavailable", "retry_after": 120}""", SourceResult.Pending, "Linia nu răspunde acum la Traqo; datele vin mai târziu.");
        await Refused(502, """{"statusCode": 502, "statusMessage": "Bad Gateway", "data": {"error": "carrier_unavailable"}}""", SourceResult.Unavailable, "Traqo: eroare 502; se întreabă din nou mai târziu.");
        await Refused(200, """{"success": true, "data": null}""", SourceResult.Unavailable, "Traqo a dat un răspuns pe care aplicația nu-l înțelege.");
    }

    [Fact]
    public async Task ARateLimitSaysWhenToAskAgain()
    {
        // pe minut: după retryAfter secunde (forma cu data.error)
        var minute = await Answer(429, """{"success": false, "statusCode": 429, "message": "Rate limit exceeded", "data": {"error": "rate_limit_exceeded", "limit": 30, "retryAfter": 42}}""");
        Assert.Equal((SourceResult.Unavailable, clock.GetLocalNow().AddSeconds(42)), (minute.Result, minute.AskAgainAt));

        // reîntrebările zilei: după retry_after_hours (forma cu data.code)
        var day = await Answer(429, """{"statusCode": 429, "statusMessage": "Too Many Requests", "data": {"code": "READD_RATE_LIMITED", "billing_impact": "none", "retry_after_hours": 6}}""");
        Assert.Equal(clock.GetLocalNow().AddHours(6), day.AskAgainAt);
    }

    [Fact]
    public async Task WithoutAKeyOrAServerNothingIsFound()
    {
        Assert.Equal("Traqo nu răspunde.", (await Source().TrackAsync(Number)).Message); // nimic pus la adresă: status 0

        await secrets.SetAsync("containers.traqo.apiKey", null);
        var missing = await Source().TrackAsync(Number);
        Assert.Equal((SourceResult.NoAccess, "Traqo: lipsește cheia API (Containere → Surse)."), (missing.Result, missing.Message));
        Assert.Single(http.Requests); // fără cheie nu se trimite nimic
    }

    private TraqoSource Source() => new(http, secrets, clock, new Uri("https://api.test/v1/"));

    private Task<SourceAnswer> Answer(int status, string body)
    {
        http.On("GET", "/container/MRSU6859427", status, JsonNode.Parse(body));

        return Source().TrackAsync(Number);
    }

    private async Task Refused(int status, string body, SourceResult result, string message)
    {
        var answer = await Answer(status, body);
        Assert.Equal((result, message, (ContainerTrack?)null), (answer.Result, answer.Message, answer.Track));
    }

    private static DateTimeOffset At(int year, int month, int day, int hour, int minute) =>
        RomanianClock.At(new DateTime(year, month, day, hour, minute, 0));
}
