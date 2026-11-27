using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
        Assert.Contains("AVZ-7781", await PageAsync(browser, "/inbound"), StringComparison.Ordinal);

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "b 214 mkd" }, ("status", "at_gate"), ("plate", "B 214 MKD"));
        Assert.Equal("Depozitul nu are rampa 9.", await RefusedAsync(browser, id, "dock", new JsonObject { ["dock"] = 9 }));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 }, ("status", "unloading"), ("dock", 2));

        // pagina de recepție are câmpuri doar cât se descarcă
        Assert.Contains("name=\"received\"", await PageAsync(browser, $"/inbound/receive/{id}"), StringComparison.Ordinal);

        Assert.Equal("Scrie cantitățile ca numere.", await RefusedAsync(browser, id, "receive", Lines(("SKU-1", null, null)))); // un câmp gol
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.JsonAsync(HttpMethod.Post, $"/api/arrivals/{id}/receive", Lines(("SKU-1", "multe", null)))).Status); // nu e un număr
        await RefusedAsync(browser, id, "receive", Lines(("SKU-1", 96, 0))); // lipsește un produs
        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 30, 0)), ("status", "received"), ("issues", 1));
        Assert.DoesNotContain("name=\"received\"", await PageAsync(browser, $"/inbound/receive/{id}"), StringComparison.Ordinal);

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
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/inbound/receive/{second + 1}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/inbound/receive/abc")).StatusCode);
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

        var list = await PageAsync(browser, "/inbound");
        Assert.Contains("<span class=\"status-chip is-danger\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>Întârzie 30 min</span>", list, StringComparison.Ordinal);
        Assert.Contains("<span class=\"status-chip is-warning\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>La poartă de 40 min</span>", list, StringComparison.Ordinal);
        Assert.Contains("<span class=\"status-chip\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>Programată</span>", list, StringComparison.Ordinal); // AVZ-SOON, în toleranță
        Assert.Contains("class=\"dock-now\" style=\"left: 78.571%\"", await PageAsync(browser, "/inbound/docks"), StringComparison.Ordinal); // 17:00 din 06:00–20:00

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
        Assert.Contains("data-number=\"AVZ-7781\"", await PageAsync(browser, "/" + Text(hit, "url")), StringComparison.Ordinal);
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

        var list = await PageAsync(browser, "/inbound");
        Assert.Contains("<a href=\"/inbound?date=2026-11-18\" class=\"status-menu-item active\" aria-current=\"page\">\n      <span>Toate</span><span class=\"status-menu-count\">6</span>", list, StringComparison.Ordinal);
        Assert.Contains("href=\"/inbound?date=2026-11-18&amp;status=at_gate\" class=\"status-menu-item is-warning\" aria-current=\"false\">", list, StringComparison.Ordinal);
        Assert.Contains("href=\"/inbound?date=2026-11-18&amp;status=unloading\" class=\"status-menu-item is-accent\"", list, StringComparison.Ordinal);
        Assert.Contains("6 din 6 · 4 rampe", list, StringComparison.Ordinal);
        Assert.Equal(6, Regex.Count(list, "class=\"status-menu-count\">1<")); // câte una din fiecare stare
        Assert.Contains("data-action=\"check-in\">A sosit</button>", list, StringComparison.Ordinal);
        Assert.Contains("data-action=\"cancel\">Anulează avizul</button>", list, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Mai mult pentru AVZ-1\"", list, StringComparison.Ordinal);
        Assert.Contains("data-action=\"dock\">La rampă</button>", list, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"btn btn-sm btn-primary\" href=\"/inbound/receive/{ids[2]}\">Recepție</a>", list, StringComparison.Ordinal);
        Assert.Contains("data-action=\"depart\">A plecat</button>", list, StringComparison.Ordinal);
        Assert.Contains($"href=\"/inbound/receive/{ids[3]}\" aria-label=\"Detalii recepție AVZ-4\"", list, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"btn btn-sm btn-outline-secondary\" href=\"/inbound/receive/{ids[4]}\">Detalii</a>", list, StringComparison.Ordinal);
        Assert.Contains($"<a class=\"btn btn-sm btn-outline-secondary\" href=\"/inbound/receive/{ids[5]}\">Detalii</a>", list, StringComparison.Ordinal);
        Assert.Contains($"<tr data-arrival=\"{ids[0]}\" data-number=\"AVZ-1\" data-plate=\"\" data-dock=\"1\">", list, StringComparison.Ordinal);
        Assert.Contains($"<tr data-arrival=\"{ids[1]}\" data-number=\"AVZ-2\" data-plate=\"B 1 ABC\" data-dock=\"2\">", list, StringComparison.Ordinal);
        Assert.Contains("<td class=\"mono d-none d-sm-table-cell\">10:00–11:00</td>", list, StringComparison.Ordinal);
        Assert.Contains("<span class=\"status-chip is-danger\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>Recepționată · cu diferențe</span>", list, StringComparison.Ordinal);
        Assert.Contains("<span class=\"status-chip\"><span class=\"statusbar-dot\" aria-hidden=\"true\"></span>Plecată</span>", list, StringComparison.Ordinal);
        Assert.Contains("<td class=\"mono\">—</td>", list, StringComparison.Ordinal); // fără număr auto
        Assert.DoesNotContain("AVZ-ALTA-ZI", list, StringComparison.Ordinal);

        // o stare: doar ea, iar meniul o arată aleasă
        var atGate = await PageAsync(browser, "/inbound?date=2026-11-18&status=at_gate");
        Assert.Contains("data-number=\"AVZ-2\"", atGate, StringComparison.Ordinal);
        Assert.DoesNotContain("data-number=\"AVZ-1\"", atGate, StringComparison.Ordinal);
        Assert.Contains("class=\"status-menu-item is-warning active\" aria-current=\"page\"", atGate, StringComparison.Ordinal);
        Assert.Contains("<option value=\"at_gate\" selected=\"selected\">", atGate, StringComparison.Ordinal);
        Assert.Contains("1 din 6", atGate, StringComparison.Ordinal);

        // căutarea: avizul, furnizorul sau numărul auto, fără diacritice și litere mari
        var byPlate = await PageAsync(browser, "/inbound?q=+b+1+abc+");
        Assert.Equal(4, Regex.Count(byPlate, "<tr data-arrival=")); // cele cu număr auto
        Assert.Contains("name=\"q\" value=\"b 1 abc\"", byPlate, StringComparison.Ordinal);
        var bySupplier = await PageAsync(browser, "/inbound?q=T%C3%A8XTIL&status=scheduled");
        Assert.Contains("data-number=\"AVZ-1\"", bySupplier, StringComparison.Ordinal);
        Assert.Contains("value=\"TèXTIL\"", bySupplier, StringComparison.Ordinal);
        Assert.Contains("href=\"/inbound?date=2026-11-18&amp;q=T%C3%A8XTIL\" class=\"status-menu-item\"", bySupplier, StringComparison.Ordinal); // „Toate”, cu aceeași căutare
        Assert.Contains("href=\"/inbound?date=2026-11-18&amp;status=scheduled\">Resetează filtrele</a>", bySupplier, StringComparison.Ordinal);
        Assert.Contains("Nicio sosire pentru filtrele alese.", await PageAsync(browser, "/inbound?q=nimic"), StringComparison.Ordinal);

        // altă zi; o zi care nu există e azi
        var otherDay = await PageAsync(browser, "/inbound?date=2026-11-19");
        Assert.Contains("data-number=\"AVZ-ALTA-ZI\"", otherDay, StringComparison.Ordinal);
        Assert.Contains("class=\"status-menu-item is-empty\"", otherDay, StringComparison.Ordinal);
        Assert.Contains("Niciun aviz pentru ziua aleasă.", await PageAsync(browser, "/inbound?date=2026-11-20"), StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-18\"", await PageAsync(browser, "/inbound?date=2026-02-30"), StringComparison.Ordinal);
        Assert.Contains("<title>Sosiri · Logistics</title>", list, StringComparison.Ordinal);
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

        var docks = await PageAsync(browser, "/inbound/docks?date=2026-11-19");
        Assert.Contains("5 sosiri · 05:00–21:00", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"--hours: 16\"", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"left: 0%\">05:00</span>", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"left: 6.25%\">06:00</span>", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"left: 93.75%\">20:00</span>", docks, StringComparison.Ordinal);
        Assert.Equal(["Rampa 1", "Rampa 2", "Rampa 3", "Rampa 4", "Fără rampă"], Regex.Matches(docks, "<h2 id=\"dock-heading-\\d+\">([^<]+)</h2>").Select(m => m.Groups[1].Value));
        Assert.Contains("href=\"/inbound?date=2026-11-19&amp;q=AVZ-DEVREME\"", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"--slot-left: 3.125%; --slot-width: 6.25%; --track: 0\"", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"--slot-left: 6.25%; --slot-width: 6.25%; --track: 1\"", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"--slot-left: 9.375%; --slot-width: 6.25%; --track: 0\"", docks, StringComparison.Ordinal);
        Assert.Contains("style=\"--slot-left: 91.667%; --slot-width: 6.25%; --track: 0\"", docks, StringComparison.Ordinal);
        Assert.DoesNotContain("AVZ-ANULAT", docks, StringComparison.Ordinal);
        Assert.DoesNotContain("dock-now", docks, StringComparison.Ordinal); // nu e azi
        Assert.Contains("value=\"2026-11-19\"", docks, StringComparison.Ordinal);

        // una care se termină fix la ora 21: fereastra până la 21:00, nu mai departe; una de 2 minute se vede tot
        await AnnounceAsync("AVZ-ULTIM", "20:00", dock: 1, day: "2026-11-20");
        await AnnounceAsync("AVZ-SCURT", "12:00", dock: 2, day: "2026-11-20", slotMinutes: 2);
        var later = await PageAsync(browser, "/inbound/docks?date=2026-11-20");
        Assert.Contains("2 sosiri · 06:00–21:00", later, StringComparison.Ordinal);
        Assert.Contains("style=\"--slot-left: 40%; --slot-width: 0.5%; --track: 0\"", later, StringComparison.Ordinal);

        // azi, fără sosiri: fereastra 06:00–20:00, linia „acum” și fără „Fără rampă”
        var today = await PageAsync(browser, "/inbound/docks");
        Assert.Contains("0 sosiri · 06:00–20:00", today, StringComparison.Ordinal);
        Assert.Contains("4 rampe libere acum", today, StringComparison.Ordinal);
        Assert.Contains("class=\"dock-now\"", today, StringComparison.Ordinal);
        Assert.DoesNotContain("Fără rampă", today, StringComparison.Ordinal);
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

        var docks = await PageAsync(browser, "/inbound/docks");
        Assert.Contains("dock-slot is-late", docks, StringComparison.Ordinal);
        Assert.Contains("dock-slot is-unloading", docks, StringComparison.Ordinal);
        Assert.Contains("2 rampe libere acum", docks, StringComparison.Ordinal);
        Assert.Contains($"href=\"/inbound/receive/{previous}\" aria-label=\"Recepție AVZ-ZIUA-TRECUTA\"", docks, StringComparison.Ordinal);
        Assert.DoesNotContain("rampe libere acum", await PageAsync(browser, "/inbound/docks?date=2026-11-17"), StringComparison.Ordinal);
        await StepAsync(browser, done, "receive", Lines(("SKU-1", 96, 0), ("SKU-2", 30, 0)));
        var after = await PageAsync(browser, "/inbound/docks");
        Assert.Contains("dock-slot is-done", after, StringComparison.Ordinal);
        Assert.Contains("3 rampe libere acum", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDocksAreThoseOfThePublishedWarehouseLayout()
    {
        await PublishDocksAsync(5, 1, 2); // rampa 3 nu mai e în configurație, a apărut rampa 5
        await AnnounceAsync("AVZ-RAMPA-SCOASA", "15:00", dock: 3);
        var id = await AnnounceAsync("AVZ-RAMPA-5", "16:00", dock: 5);
        using var browser = await LoginAsync();

        var docks = await PageAsync(browser, "/inbound/docks");
        Assert.Equal(["Rampa 1", "Rampa 2", "Rampa 5", "Fără rampă"], Regex.Matches(docks, "<h2 id=\"dock-heading-\\d+\">([^<]+)</h2>").Select(m => m.Groups[1].Value));
        Assert.Contains("3 rampe libere acum", docks, StringComparison.Ordinal);
        Assert.Contains("q=AVZ-RAMPA-5\"", docks[docks.IndexOf("dock-heading-5\"", StringComparison.Ordinal)..docks.IndexOf("dock-heading-0\"", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("q=AVZ-RAMPA-SCOASA\"", docks[docks.IndexOf("dock-heading-0\"", StringComparison.Ordinal)..], StringComparison.Ordinal); // nu dispare de pe pagină

        var list = await PageAsync(browser, "/inbound");
        Assert.Contains("data-docks=\"1,2,5\"", list, StringComparison.Ordinal);
        Assert.Contains("2 din 2 · 3 rampe", list, StringComparison.Ordinal);

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 1 ABC" });
        Assert.Equal("Depozitul nu are rampa 3.", await RefusedAsync(browser, id, "dock", new JsonObject { ["dock"] = 3 }));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 5 }, ("dock", 5));
        Assert.Contains("2 rampe libere acum", await PageAsync(browser, "/inbound/docks"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheReceivePageShowsTheArrivalAndWhatCame()
    {
        var id = await AnnounceAsync("AVZ-7781", "16:00", dock: 2);
        using var browser = await LoginAsync();

        var before = await PageAsync(browser, $"/inbound/receive/{id}");
        Assert.Contains("<title>Recepție AVZ-7781 · Logistics</title>", before, StringComparison.Ordinal);
        Assert.Contains("<dd>Textil Prod SRL<span class=\"receive-sub mono\">CUI 18216962</span></dd>", before, StringComparison.Ordinal);
        Assert.Contains("<dd>18.11.2026, 16:00–17:00</dd>", before, StringComparison.Ordinal);
        Assert.Contains("<dd class=\"mono\">— · — · —</dd>", before, StringComparison.Ordinal);
        Assert.Contains("Recepția se face după ce camionul trage la rampă (Programată acum).", before, StringComparison.Ordinal);
        Assert.Contains("<a class=\"btn btn-sm btn-outline-secondary\" href=\"/inbound?date=2026-11-18\">← Sosirile zilei</a>", before, StringComparison.Ordinal);
        Assert.Contains("<tr data-line=\"SKU-1\" data-expected=\"96\" data-unit=\"BUC\" data-has-issue=\"false\">", before, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num d-none d-sm-table-cell\">—</td>", before, StringComparison.Ordinal); // nimic primit încă

        await StepAsync(browser, id, "check-in", new JsonObject { ["plate"] = "B 214 MKD" });
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await StepAsync(browser, id, "dock", new JsonObject { ["dock"] = 2 });
        var open = await PageAsync(browser, $"/inbound/receive/{id}");
        Assert.Contains("name=\"received\" value=\"96\"", open, StringComparison.Ordinal);
        Assert.Contains("inputmode=\"decimal\" name=\"received\"", open, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Primit: Tricouri din bumbac\"", open, StringComparison.Ordinal);
        Assert.Contains("Confirmă recepția", open, StringComparison.Ordinal);
        Assert.Contains($"data-arrival=\"{id}\" data-back=\"/inbound?date=2026-11-18\"", open, StringComparison.Ordinal);
        Assert.DoesNotContain("trage la rampă", open, StringComparison.Ordinal);

        await StepAsync(browser, id, "receive", Lines(("SKU-1", 90, 2), ("SKU-2", 30, 0)));
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await StepAsync(browser, id, "resolve", new JsonObject { ["note"] = "Furnizorul trimite diferența" });
        var after = await PageAsync(browser, $"/inbound/receive/{id}");
        Assert.Contains("<dd class=\"mono\">B 214 MKD</dd>", after, StringComparison.Ordinal);
        Assert.Contains("<dd class=\"mono\">17:00 · 17:05 · 17:05</dd>", after, StringComparison.Ordinal);
        Assert.Contains("<td class=\"d-none d-sm-table-cell text-danger\">lipsă 6 BUC, deteriorat 2 BUC</td>", after, StringComparison.Ordinal);
        Assert.Contains("<td class=\"d-none d-sm-table-cell cell-muted\">—</td>", after, StringComparison.Ordinal); // prosoapele au venit toate
        Assert.Contains("Diferențe lămurite la 18.11 17:10: Furnizorul trimite diferența", after, StringComparison.Ordinal);
        Assert.Contains("<span class=\"status-chip is-success\">", after, StringComparison.Ordinal);
        Assert.DoesNotContain("trage la rampă", after, StringComparison.Ordinal); // recepționată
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
        Assert.Contains("data-docks=\"1,2,3,4\"", await PageAsync(browser, "/inbound"), StringComparison.Ordinal);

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
