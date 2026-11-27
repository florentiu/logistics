using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Sosirile, prin HTTP (ceasul la 18.11, 17:00):
/// paginile (lista, rampele, recepția, neconformitățile), pașii unui camion (poartă, rampă,
/// recepție cu diferențe, plecare, lămurire), regulile rampelor, istoricul, căutarea și ce
/// apare la „De rezolvat”. Pagina Istoric vine cu ea.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class InboundTest(TestDatabase database) : IAsyncLifetime
{
    private TestApp app = new();

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task ATruckGoesFromGateToDepartureAndItsDifferencesGetResolved()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();
        Assert.Equal(["AVZ-7781"], Numbers(await browser.GetJsonAsync("/api/arrivals")));

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "b 214 mkd" }, ("status", "at_gate"), ("plate", "B 214 MKD"));
        Assert.Equal("Depozitul nu are rampa 9.", await RefusedAsync(browser, id, "dock", new JsonObject { ["dock"] = 9 }));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 }, ("status", "unloading"), ("dock", 2));

        // recepția se completează doar cât se descarcă
        Assert.True((await browser.GetJsonAsync($"/api/arrivals/{id}"))["open"]!.GetValue<bool>());

        Assert.Equal("Scrie cantitățile ca numere.", await RefusedAsync(browser, id, "receive", Lines(("SKU-1", null, null)))); // un câmp gol
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/receive", Lines(("SKU-1", "multe", null)))).Status); // nu e un număr
        await RefusedAsync(browser, id, "receive", Lines(("SKU-1", 96, 0))); // lipsește un produs
        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 30, 0)), ("status", "received"), ("issues", 1));
        Assert.False((await browser.GetJsonAsync($"/api/arrivals/{id}"))["open"]!.GetValue<bool>());

        await StepAsync(browser, id, "depart", null, ("status", "departed"));
        await RefusedAsync(browser, id, "cancel", null);

        Assert.Contains("lipsă 6 BUC, deteriorat 2 BUC", await PageAsync(browser, "/inbound/issues"), StringComparison.Ordinal);
        var issue = (await AttentionAsync(browser))["inbound.issues"];
        Assert.Equal("Diferențe la recepția AVZ-7781", issue!["title"]!.GetValue<string>());
        await RefusedAsync(browser, id, "resolve", new JsonObject { ["note"] = "x" });
        await StepAsync(browser, id, "resolve", new JsonObject { ["note"] = "Furnizorul trimite diferența" });
        Assert.False((await AttentionAsync(browser)).ContainsKey("inbound.issues"));
        Assert.DoesNotContain("AVZ-7781", await PageAsync(browser, "/inbound/issues"), StringComparison.Ordinal);

        // fiecare pas, în istoric, pe numele dispecerului
        Assert.Equal(
            """[{"action":"arrival.checked_in","user_name":"Ana Test"},{"action":"arrival.docked","user_name":"Ana Test"},{"action":"arrival.received","user_name":"Ana Test"},{"action":"arrival.departed","user_name":"Ana Test"},{"action":"arrival.resolved","user_name":"Ana Test"}]""",
            (await database.RowsAsync(db => db.History.Where(h => h.Subject == "AVZ-7781").OrderBy(h => h.Id).Select(h => new { h.Action, h.UserName }))).ToJsonString());
        Assert.Contains(
            "Tricouri din bumbac: lipsă 6 BUC, deteriorat 2 BUC",
            await database.QueryAsync(db => db.History.Where(h => h.Action == "arrival.received").Select(h => h.Details).SingleAsync()),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADockTakesOneTruckAtATime()
    {
        var first = await AnnounceAsync("AVZ-1", "15:00", dock: 1);
        var second = await AnnounceAsync("AVZ-2", "15:00", dock: 1);
        using var browser = await LoginAsync();
        foreach (var id in new[] { first, second })
        {
            await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
        }

        await StepAsync(browser, first, "dock", new JsonObject { ["dock"] = 1 });
        Assert.Equal("La rampa 1 se descarcă AVZ-1 (Textil Prod SRL). Alege altă rampă.", await RefusedAsync(browser, second, "dock", new JsonObject { ["dock"] = 1 }));
        await StepAsync(browser, second, "dock", new JsonObject { ["dock"] = 3 });

        var missing = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{second + 1}/depart"); // id-urile cresc mereu: următorul nu există încă
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.NotNull(missing.Body!["detail"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, "/api/arrivals/abc/depart")).Status);
        var unknown = await browser.JsonAsync(HttpMethod.Get, $"/api/arrivals/{second + 1}");
        Assert.Equal(HttpStatusCode.NotFound, unknown.Status);
        Assert.NotNull(unknown.Body!["detail"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/arrivals/abc")).Status);
    }

    [Fact]
    public async Task LateTrucksWaitingTrucksAndDifferencesNeedSomeone()
    {
        await app.DisposeAsync();
        app = new TestApp(start: new DateTime(2026, 11, 18, 16, 20, 0)); // camionul de la poartă intră la 16:20 (conturile sunt deja în bază)
        await AnnounceAsync("AVZ-LATE", "16:30", dock: 1); // 30 min întârziere la 17:00
        await AnnounceAsync("AVZ-SOON", "16:50", dock: 2); // 10 min: încă în toleranță
        var waiting = await AnnounceAsync("AVZ-GATE", "16:00", dock: 3);
        using var browser = await LoginAsync();
        await StepAsync(browser, waiting, "check-in", new JsonObject { ["plate"] = "CJ 40 LGT" });
        app.Clock.Advance(TimeSpan.FromMinutes(40)); // 17:00

        var items = await AttentionAsync(browser);
        Assert.Equal(
            ("critical", "AVZ-LATE întârzie 30 min", "Textil Prod SRL, programat la 16:30 pe rampa 1.", "inbound?date=2026-11-18&status=scheduled"),
            (Text(items["inbound.late"], "severity"), Text(items["inbound.late"], "title"), Text(items["inbound.late"], "detail"), Text(items["inbound.late"], "url")));
        Assert.Equal(
            ("warning", "Un camion așteaptă la poartă de 40 min", "inbound?date=2026-11-18&status=at_gate"),
            (Text(items["inbound.gate"], "severity"), Text(items["inbound.gate"], "title"), Text(items["inbound.gate"], "url")));
        Assert.False(items.ContainsKey("inbound.issues"));
        Assert.Equal("inbound.late", items.First().Key); // cele critice întâi

        var list = await browser.GetJsonAsync("/api/arrivals");
        Assert.Equal(("danger", "Întârzie 30 min"), State(list, "AVZ-LATE"));
        Assert.Equal(("warning", "La poartă de 40 min"), State(list, "AVZ-GATE"));
        Assert.Equal(("", "Programată"), State(list, "AVZ-SOON")); // în toleranță
        Assert.Equal(78.571, (await browser.GetJsonAsync("/api/arrivals/docks"))["nowLeft"]!.GetValue<double>()); // 17:00 din 06:00–20:00

        app.Clock.Advance(TimeSpan.FromMinutes(10)); // 17:10: și AVZ-SOON a trecut de toleranță
        Assert.Equal(
            ("2 camioane întârziate", "Cel mai întârziat: AVZ-LATE, 40 min."),
            (Text((await AttentionAsync(browser))["inbound.late"], "title"), Text((await AttentionAsync(browser))["inbound.late"], "detail")));
    }

    [Fact]
    public async Task SearchFindsArrivalsByNumberSupplierAndPlate()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();
        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 214 MKD" });

        JsonNode? hit = null;
        foreach (var query in new[] { "avz-7781", "textil prod", "b214mkd" })
        {
            var groups = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(query))).Body!["groups"]!.AsArray();
            hit = groups.Single(g => g!["title"]!.GetValue<string>() == "Sosiri")!["hits"]![0];
            Assert.Equal("AVZ-7781", hit!["title"]!.GetValue<string>());
        }
        Assert.Equal(
            ("inbound?date=2026-11-18&q=AVZ-7781", "Textil Prod SRL · B 214 MKD", "18.11, 16:00 · La poartă"),
            (Text(hit, "url"), Text(hit, "detail"), Text(hit, "hint")));
        Assert.Equal(["AVZ-7781"], Numbers(await browser.GetJsonAsync("/api/arrivals" + Text(hit, "url")["inbound".Length..]))); // cu filtrele rezultatului
    }

    [Fact]
    public async Task TheListCountsEveryStatusFiltersAndOffersTheNextStep()
    {
        var ids = new List<int>();
        for (var i = 0; i < 6; i++)
        {
            ids.Add(await AnnounceAsync($"AVZ-{i + 1}", $"{10 + i}:00", dock: (i % 4) + 1));
        }
        await AnnounceAsync("AVZ-ALTA-ZI", "10:00", dock: 1, day: "2026-11-19");
        using var browser = await LoginAsync();
        // AVZ-1 programată, AVZ-2 la poartă, AVZ-3 în descărcare, AVZ-4 recepționată, AVZ-5 plecată, AVZ-6 anulată
        for (var i = 1; i <= 4; i++)
        {
            await StepAsync(browser, ids[i], "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
            if (i >= 2)
            {
                await StepAsync(browser, ids[i], "dock", new JsonObject { ["dock"] = i });
            }
            if (i >= 3)
            {
                await StepAsync(browser, ids[i], "receive", Lines(("SKU-1", i == 3 ? 90 : 96, 0), ("SKU-2", 30, 0))); // AVZ-4: cu lipsuri
            }
            if (i >= 4)
            {
                await StepAsync(browser, ids[i], "depart", null);
            }
        }
        await StepAsync(browser, ids[5], "cancel", null);

        var list = await browser.GetJsonAsync("/api/arrivals");
        Assert.Equal(("2026-11-18", 6, 6, 1), (list["date"]!.GetValue<string>(), list["total"]!.GetValue<int>(), list["found"]!.GetValue<int>(), list["page"]!.GetValue<int>()));
        Assert.Null(list["status"]);
        Assert.Equal([1, 2, 3, 4], list["docks"]!.AsArray().Select(d => d!.GetValue<int>()));
        Assert.All(list["statuses"]!.AsArray(), s => Assert.Equal(1, s!["count"]!.GetValue<int>())); // câte una din fiecare stare
        Assert.Equal(("La poartă", "warning"), (Status(list, "at_gate")["title"]!.GetValue<string>(), Status(list, "at_gate")["tone"]!.GetValue<string>()));
        Assert.Equal("accent", Status(list, "unloading")["tone"]!.GetValue<string>());
        Assert.Equal(["AVZ-1", "AVZ-2", "AVZ-3", "AVZ-4", "AVZ-5", "AVZ-6"], Numbers(list));
        Assert.DoesNotContain("AVZ-ALTA-ZI", Numbers(list));

        // pasul următor al fiecăreia; doar una programată se poate anula
        Assert.Equal(["checkIn", "dock", "receive", "depart", "details", "details"], list["arrivals"]!.AsArray().Select(a => a!["action"]!.GetValue<string>()));
        Assert.Equal([true, false, false, false, false, false], list["arrivals"]!.AsArray().Select(a => a!["cancellable"]!.GetValue<bool>()));
        var first = Row(list, "AVZ-1");
        Assert.Equal((ids[0], "Textil Prod SRL", 1, 2), (first["id"]!.GetValue<int>(), first["supplier"]!.GetValue<string>(), first["dock"]!.GetValue<int>(), first["products"]!.GetValue<int>()));
        Assert.Null(first["plate"]); // fără număr auto
        Assert.Equal((At("2026-11-18 10:00:00"), At("2026-11-18 11:00:00")), (first["expectedAt"]!.GetValue<DateTimeOffset>(), first["slotEnd"]!.GetValue<DateTimeOffset>()));
        Assert.Equal("B 1 ABC", Row(list, "AVZ-2")["plate"]!.GetValue<string>());
        Assert.Equal(("danger", "Recepționată · cu diferențe"), State(list, "AVZ-4"));
        Assert.Equal(("", "Plecată"), State(list, "AVZ-5"));
        Assert.Equal([false, false, false, true, true, false], list["arrivals"]!.AsArray().Select(a => a!["received"]!.GetValue<bool>())); // recepția, de deschis din aviz

        // o stare: doar ea
        var atGate = await browser.GetJsonAsync("/api/arrivals?date=2026-11-18&status=at_gate");
        Assert.Equal(["AVZ-2"], Numbers(atGate));
        Assert.Equal(("at_gate", 1, 6), (atGate["status"]!.GetValue<string>(), atGate["found"]!.GetValue<int>(), atGate["total"]!.GetValue<int>()));

        // căutarea: avizul, furnizorul sau numărul auto, fără diacritice și litere mari
        Assert.Equal(4, Numbers(await browser.GetJsonAsync("/api/arrivals?q=+b+1+abc+")).Count); // cele cu număr auto
        Assert.Equal(["AVZ-1"], Numbers(await browser.GetJsonAsync("/api/arrivals?q=T%C3%A8XTIL&status=scheduled")));
        Assert.Empty(Numbers(await browser.GetJsonAsync("/api/arrivals?q=nimic")));

        // altă zi; o stare necunoscută e ca lipsă
        var otherDay = await browser.GetJsonAsync("/api/arrivals?date=2026-11-19");
        Assert.Equal(["AVZ-ALTA-ZI"], Numbers(otherDay));
        Assert.Equal(0, Status(otherDay, "at_gate")["count"]!.GetValue<int>());
        Assert.Equal(0, (await browser.GetJsonAsync("/api/arrivals?date=2026-11-20"))["total"]!.GetValue<int>());
        Assert.Null((await browser.GetJsonAsync("/api/arrivals?status=nimic"))["status"]);
    }

    [Fact]
    public async Task WithoutAnAccountTheListIs401()
    {
        using var guest = app.Browser();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.JsonAsync(HttpMethod.Get, "/api/arrivals")).Status);
    }

    [Fact]
    public async Task TheDocksPageShowsEachDockWithItsTrucksOnTheHours()
    {
        await AnnounceAsync("AVZ-DEVREME", "05:30", dock: 1, day: "2026-11-19"); // fereastra începe la 05:00
        await AnnounceAsync("AVZ-SUPRAPUS", "06:00", dock: 1, day: "2026-11-19");
        await AnnounceAsync("AVZ-URMATOR", "06:30", dock: 1, day: "2026-11-19");
        await AnnounceAsync("AVZ-TARZIU", "19:40", dock: 2, day: "2026-11-19"); // se termină la 20:40: fereastra merge până la 21:00
        await AnnounceAsync("AVZ-FARA", "12:00", dock: null, day: "2026-11-19");
        var cancelled = await AnnounceAsync("AVZ-ANULAT", "09:00", dock: 3, day: "2026-11-19");
        using var browser = await LoginAsync();
        await StepAsync(browser, cancelled, "cancel", null);

        var docks = await browser.GetJsonAsync("/api/arrivals/docks?date=2026-11-19");
        Assert.Equal(("2026-11-19", 5, 16), (Text(docks, "date"), docks["arrivals"]!.GetValue<int>(), docks["hours"]!.GetValue<int>()));
        Assert.Equal((At("2026-11-19 05:00:00"), At("2026-11-19 21:00:00")), (docks["start"]!.GetValue<DateTimeOffset>(), docks["end"]!.GetValue<DateTimeOffset>()));
        Assert.Equal([1, 2, 3, 4, 0], Lanes(docks)); // 0: fără rampă
        Assert.Equal((3.125, 6.25, 0), Slot(docks, "AVZ-DEVREME"));
        Assert.Equal((6.25, 6.25, 1), Slot(docks, "AVZ-SUPRAPUS")); // pe alt rând: se suprapune cu cea dinainte
        Assert.Equal((9.375, 6.25, 0), Slot(docks, "AVZ-URMATOR"));
        Assert.Equal((91.667, 6.25, 0), Slot(docks, "AVZ-TARZIU"));
        Assert.Equal(2, Lane(docks, 1)["tracks"]!.GetValue<int>());
        Assert.Equal(["AVZ-FARA"], Lane(docks, 0)["slots"]!.AsArray().Select(slot => Text(slot, "number")));
        Assert.DoesNotContain("AVZ-ANULAT", docks.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal(("scheduled", "Programată"), (Text(SlotOf(docks, "AVZ-DEVREME"), "state"), Text(SlotOf(docks, "AVZ-DEVREME"), "title")));
        Assert.Null(docks["nowLeft"]); // nu e azi
        Assert.Null(docks["free"]);

        // una care se termină fix la ora 21: fereastra până la 21:00, nu mai departe; una de 2 minute se vede tot
        await AnnounceAsync("AVZ-ULTIM", "20:00", dock: 1, day: "2026-11-20");
        await AnnounceAsync("AVZ-SCURT", "12:00", dock: 2, day: "2026-11-20", slotMinutes: 2);
        var later = await browser.GetJsonAsync("/api/arrivals/docks?date=2026-11-20");
        Assert.Equal((2, At("2026-11-20 06:00:00"), At("2026-11-20 21:00:00")), (later["arrivals"]!.GetValue<int>(), later["start"]!.GetValue<DateTimeOffset>(), later["end"]!.GetValue<DateTimeOffset>()));
        Assert.Equal((40.0, 0.5, 0), Slot(later, "AVZ-SCURT"));

        // azi, fără sosiri: fereastra 06:00–20:00, linia „acum” și fără „Fără rampă”
        var today = await browser.GetJsonAsync("/api/arrivals/docks");
        Assert.Equal((0, At("2026-11-18 06:00:00"), At("2026-11-18 20:00:00")), (today["arrivals"]!.GetValue<int>(), today["start"]!.GetValue<DateTimeOffset>(), today["end"]!.GetValue<DateTimeOffset>()));
        Assert.Equal(4, today["free"]!.GetValue<int>());
        Assert.NotNull(today["nowLeft"]);
        Assert.Equal([1, 2, 3, 4], Lanes(today));
    }

    [Fact]
    public async Task TheDocksPageColorsLateAndFinishedTrucks()
    {
        await AnnounceAsync("AVZ-INTARZIAT", "16:00", dock: 1); // la 17:00: o oră după programare
        var done = await AnnounceAsync("AVZ-GATA", "15:00", dock: 2);
        var previous = await AnnounceAsync("AVZ-ZIUA-TRECUTA", "19:00", dock: 3, day: "2026-11-17");
        using var browser = await LoginAsync();
        await StepAsync(browser, done, "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
        await StepAsync(browser, done, "dock", new JsonObject { ["dock"] = 2 });
        await StepAsync(browser, previous, "check-in", new JsonObject { ["plate"] = "B 2 ABC" });
        await StepAsync(browser, previous, "dock", new JsonObject { ["dock"] = 3 });

        var docks = await browser.GetJsonAsync("/api/arrivals/docks");
        Assert.Equal(("late", "Întârzie"), (Text(SlotOf(docks, "AVZ-INTARZIAT"), "state"), Text(SlotOf(docks, "AVZ-INTARZIAT"), "title")));
        Assert.Equal("unloading", Text(SlotOf(docks, "AVZ-GATA"), "state"));
        Assert.Equal(2, docks["free"]!.GetValue<int>());
        Assert.Equal((previous, "AVZ-ZIUA-TRECUTA"), (Lane(docks, 3)["active"]!["id"]!.GetValue<int>(), Text(Lane(docks, 3)["active"], "number"))); // se descarcă de ieri
        Assert.Null((await browser.GetJsonAsync("/api/arrivals/docks?date=2026-11-17"))["free"]);
        await StepAsync(browser, done, "receive", Lines(("SKU-1", 96, 0), ("SKU-2", 30, 0)));
        var after = await browser.GetJsonAsync("/api/arrivals/docks");
        Assert.Equal("done", Text(SlotOf(after, "AVZ-GATA"), "state"));
        Assert.Equal(3, after["free"]!.GetValue<int>());
    }

    [Fact]
    public async Task TheDocksAreThoseOfThePublishedWarehouseLayout()
    {
        await PublishDocksAsync(5, 1, 2); // rampa 3 nu mai e în configurație, a apărut rampa 5
        await AnnounceAsync("AVZ-RAMPA-SCOASA", "15:00", dock: 3);
        var id = await AnnounceAsync("AVZ-RAMPA-5", "16:00", dock: 5);
        using var browser = await LoginAsync();

        var docks = await browser.GetJsonAsync("/api/arrivals/docks");
        Assert.Equal([1, 2, 5, 0], Lanes(docks));
        Assert.Equal(3, docks["free"]!.GetValue<int>());
        Assert.Equal(["AVZ-RAMPA-5"], Lane(docks, 5)["slots"]!.AsArray().Select(slot => Text(slot, "number")));
        Assert.Equal(["AVZ-RAMPA-SCOASA"], Lane(docks, 0)["slots"]!.AsArray().Select(slot => Text(slot, "number"))); // nu dispare de pe pagină

        var list = await browser.GetJsonAsync("/api/arrivals");
        Assert.Equal([1, 2, 5], list["docks"]!.AsArray().Select(d => d!.GetValue<int>()));
        Assert.Equal((2, 2), (list["found"]!.GetValue<int>(), list["total"]!.GetValue<int>()));

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
        Assert.Equal("Depozitul nu are rampa 3.", await RefusedAsync(browser, id, "dock", new JsonObject { ["dock"] = 3 }));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 5 }, ("dock", 5));
        Assert.Equal(2, (await browser.GetJsonAsync("/api/arrivals/docks"))["free"]!.GetValue<int>());
    }

    [Fact]
    public async Task TheReceivePageShowsTheArrivalAndWhatCame()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();

        var before = await browser.GetJsonAsync($"/api/arrivals/{id}");
        Assert.Equal((id, "AVZ-7781", "Textil Prod SRL", "18216962"), (before["id"]!.GetValue<int>(), Text(before, "number"), Text(before, "supplier"), Text(before, "supplierCui")));
        Assert.Equal((At("2026-11-18 16:00:00"), At("2026-11-18 17:00:00"), "2026-11-18"), (before["expectedAt"]!.GetValue<DateTimeOffset>(), before["slotEnd"]!.GetValue<DateTimeOffset>(), Text(before, "date")));
        Assert.Equal(2, before["dock"]!.GetValue<int>());
        Assert.Null(before["plate"]);
        Assert.Null(before["arrivedAt"]);
        Assert.Null(before["dockedAt"]);
        Assert.Null(before["receivedAt"]);
        Assert.Equal(("scheduled", "Programată", ""), (Text(before["status"], "value"), Text(before["status"], "title"), Text(before["status"], "tone")));
        Assert.False(before["open"]!.GetValue<bool>()); // recepția, după ce camionul trage la rampă
        Assert.Null(before["resolved"]);
        var line = before["lines"]![0]!;
        Assert.Equal(("SKU-1", "Tricouri din bumbac", "BUC", 96m, 0m), (Text(line, "code"), Text(line, "name"), Text(line, "unit"), line["expected"]!.GetValue<decimal>(), line["damaged"]!.GetValue<decimal>()));
        Assert.Null(line["received"]); // nimic primit încă
        Assert.Null(line["issue"]);
        Assert.Empty(line["lots"]!.AsArray());

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 214 MKD" });
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 });
        var open = await browser.GetJsonAsync($"/api/arrivals/{id}");
        Assert.True(open["open"]!.GetValue<bool>());
        Assert.Equal(("unloading", "accent"), (Text(open["status"], "value"), Text(open["status"], "tone")));

        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 30, 0)));
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await StepAsync(browser, id, "resolve", new JsonObject { ["note"] = "Furnizorul trimite diferența" });
        var after = await browser.GetJsonAsync($"/api/arrivals/{id}");
        Assert.Equal("B 214 MKD", Text(after, "plate"));
        Assert.Equal(
            (At("2026-11-18 17:00:00"), At("2026-11-18 17:05:00"), At("2026-11-18 17:05:00")),
            (after["arrivedAt"]!.GetValue<DateTimeOffset>(), after["dockedAt"]!.GetValue<DateTimeOffset>(), after["receivedAt"]!.GetValue<DateTimeOffset>()));
        Assert.Equal((90m, 2m, "lipsă 6 BUC, deteriorat 2 BUC"), (after["lines"]![0]!["received"]!.GetValue<decimal>(), after["lines"]![0]!["damaged"]!.GetValue<decimal>(), Text(after["lines"]![0], "issue")));
        Assert.Null(after["lines"]![1]!["issue"]); // prosoapele au venit toate
        Assert.Equal((At("2026-11-18 17:10:00"), "Furnizorul trimite diferența"), (after["resolved"]!["at"]!.GetValue<DateTimeOffset>(), Text(after["resolved"], "note")));
        Assert.Equal(("received", "success"), (Text(after["status"], "value"), Text(after["status"], "tone")));
        Assert.False(after["open"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TheIssuesPageListsWhatIsStillOpen()
    {
        using var browser = await LoginAsync();
        Assert.Contains("0 sosiri cu diferențe nelămurite", await PageAsync(browser, "/inbound/issues"), StringComparison.Ordinal);
        Assert.Contains("Nicio diferență nelămurită.", await PageAsync(browser, "/inbound/issues"), StringComparison.Ordinal);

        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 214 MKD" });
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 });
        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 31, 0)));

        var issues = await PageAsync(browser, "/inbound/issues");
        Assert.Contains("O sosire cu diferențe nelămurite", issues, StringComparison.Ordinal);
        Assert.Contains($"href=\"/inbound/receive/{id}\">AVZ-7781</a>", issues, StringComparison.Ordinal);
        Assert.Contains(">18.11.2026 17:00</time>", issues, StringComparison.Ordinal);
        Assert.Contains(">Prosoape din bumbac</strong>", issues, StringComparison.Ordinal);
        Assert.Contains(">în plus 1 BUC</span>", issues, StringComparison.Ordinal);
        Assert.Contains(">Anunțat 30 BUC</span>", issues, StringComparison.Ordinal);
        Assert.Contains("data-action=\"resolve\">Rezolvă</button>", issues, StringComparison.Ordinal);
        Assert.Equal([1, 2, 3, 4], (await browser.GetJsonAsync("/api/arrivals"))["docks"]!.AsArray().Select(d => d!.GetValue<int>()));

        var filtered = await PageAsync(browser, "/inbound/issues?q=sku2");
        Assert.Contains("1 din 1 sosire cu diferențe nelămurite", filtered, StringComparison.Ordinal);
        Assert.Contains(">Tricouri din bumbac</strong>", filtered, StringComparison.Ordinal); // avizul păstrează toate diferențele
        Assert.Contains("Nicio neconformitate pentru căutarea aleasă.", await PageAsync(browser, "/inbound/issues?q=inexistent"), StringComparison.Ordinal);
        await StepAsync(browser, id, "resolve", new JsonObject { ["note"] = "Furnizorul trimite diferența" });
        Assert.DoesNotContain("data-number=\"AVZ-7781\"", await PageAsync(browser, "/inbound/issues"), StringComparison.Ordinal);
    }

    private async Task<int> AnnounceAsync(string number, string time, int? dock, string day = "2026-11-18", int slotMinutes = 60)
    {
        var arrivals = app.Services.GetRequiredService<IArrivalRepository>();
        var saved = await arrivals.SaveAsync(Arrival.Announce(
            number, "Textil Prod SRL", "18216962", At($"{day} {time}:00"), slotMinutes, dock, null,
            [new ArrivalLine("SKU-1", "Tricouri din bumbac", "BUC", 96), new ArrivalLine("SKU-2", "Prosoape din bumbac", "BUC", 30)],
            At("2026-11-17 15:00:00")));

        return saved.Id!.Value;
    }

    // o versiune publicată a configurației depozitului, cu rampele date pe peretele de est
    private async Task PublishDocksAsync(params int[] numbers)
    {
        var layout = new WarehouseLayout
        {
            Building = new Building(30_000, 20_000, 8_000),
            Docks = [.. numbers.Select((number, i) => new Dock { Id = $"dock-{number}", Number = number, Wall = "E", Offset = 4_000 * (i + 1), Width = 3_500 })],
        };
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ILayoutStore>().PublishAsync(layout, 0, "Șef Test", app.Clock.GetLocalNow());
    }

    private static List<string> Numbers(JsonNode list) => [.. list["arrivals"]!.AsArray().Select(a => a!["number"]!.GetValue<string>())];

    private static JsonNode Row(JsonNode list, string number) => list["arrivals"]!.AsArray().Single(a => a!["number"]!.GetValue<string>() == number)!;

    private static List<int> Lanes(JsonNode docks) => [.. docks["lanes"]!.AsArray().Select(lane => lane!["number"]!.GetValue<int>())];

    private static JsonNode Lane(JsonNode docks, int number) => docks["lanes"]!.AsArray().Single(lane => lane!["number"]!.GetValue<int>() == number)!;

    private static JsonNode SlotOf(JsonNode docks, string number) =>
        docks["lanes"]!.AsArray().SelectMany(lane => lane!["slots"]!.AsArray()).Single(slot => slot!["number"]!.GetValue<string>() == number)!;

    /// <summary>Unde e o programare pe fereastra zilei: începutul și lățimea, în procente, și rândul ei pe rampă.</summary>
    private static (double Left, double Width, int Track) Slot(JsonNode docks, string number)
    {
        var slot = SlotOf(docks, number);

        return (slot["left"]!.GetValue<double>(), slot["width"]!.GetValue<double>(), slot["track"]!.GetValue<int>());
    }

    /// <summary>Ce arată coloana Stare a unei sosiri: culoarea și textul.</summary>
    private static (string Tone, string Title) State(JsonNode list, string number) =>
        (Row(list, number)["state"]!["tone"]!.GetValue<string>(), Row(list, number)["state"]!["title"]!.GetValue<string>());

    private static JsonNode Status(JsonNode list, string value) => list["statuses"]!.AsArray().Single(s => s!["value"]!.GetValue<string>() == value)!;

    private static async Task<string> PageAsync(TestBrowser browser, string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private async Task<TestBrowser> LoginAsync()
    {
        var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        return browser;
    }

    // un pas reușit: 200 și sosirea cu valorile așteptate
    private static async Task StepAsync(TestBrowser browser, int id, string step, JsonNode? body, params (string Field, object Value)[] expected)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
        Assert.True(answer.Status == HttpStatusCode.OK, $"{step}: {answer.Text}");
        foreach (var (field, value) in expected)
        {
            Assert.Equal(value.ToString(), answer.Body!["arrival"]![field]!.ToString());
        }
    }

    // un pas refuzat: 422 și mesajul
    private static async Task<string> RefusedAsync(TestBrowser browser, int id, string step, JsonNode? body)
    {
        var answer = await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/{step}", body);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);

        return answer.Body!["detail"]!.GetValue<string>();
    }

    private static JsonObject Lines(params (string Code, object? Received, object? Damaged)[] lines) => new()
    {
        ["lines"] = new JsonObject(lines.Select(l => KeyValuePair.Create(l.Code, (JsonNode?)new JsonObject
        {
            ["received"] = l.Received is null ? null : JsonValue.Create(l.Received),
            ["damaged"] = l.Damaged is null ? null : JsonValue.Create(l.Damaged),
        }))),
    };

    private static async Task<Dictionary<string, JsonNode?>> AttentionAsync(TestBrowser browser) =>
        (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray()
            .ToDictionary(i => i!["key"]!.GetValue<string>(), i => i);

    private static string Text(JsonNode? item, string field) => item![field]!.GetValue<string>();

    private static DateTimeOffset At(string local) => RomanianClock.At(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture));
}
