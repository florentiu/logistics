using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Configurația depozitului, prin HTTP, pe baza de test: o citește oricine, o schimbă doar
/// administratorul; ciorna are revizie (409 peste una veche); publicarea face
/// locațiile (pagina Locații le arată), le scoate doar pe cele goale și rămâne în istoric. Și
/// pagina Locații în 3D: configurația, cu stocul, blocările și căutarea pe ea.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class WarehouseLayoutTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Rack("A", 1, 1), Location.Rack("B", 4, 2), Location.Receiving() })
        {
            await warehouse.SaveLocationAsync(location);
        }
        browser = app.Browser();
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task EveryoneReadsTheLayoutButOnlyTheAdminChangesIt()
    {
        await browser.LoginAsync("dispecer@example.com");
        var read = (await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout")).Body!;

        // fără configurație: cea de pornire, din locațiile de acum, cu rampele de la Sosiri
        Assert.Equal((0, false, true), (read["draft"]!["revision"]!.GetValue<int>(), read["canEdit"]!.GetValue<bool>(), read["changed"]!.GetValue<bool>()));
        Assert.Equal(["A", "B"], Rows(read["draft"]!["layout"]!));
        Assert.Equal(4, read["draft"]!["layout"]!["docks"]!.AsArray().Count);
        Assert.Equal("[]", read["change"]!["added"]!.ToJsonString()); // aceleași locații
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(Layout(), 0)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 0 })).Status);

        await browser.LoginAsync("admin@example.com");
        Assert.True((await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout")).Body!["canEdit"]!.GetValue<bool>());
        var saved = await SaveAsync(Layout(), 0);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal((1, "Șef Test", "[]"), (saved.Body!["draft"]!["revision"]!.GetValue<int>(), saved.Body["draft"]!["savedBy"]!.GetValue<string>(), saved.Body["issues"]!.ToJsonString()));
    }

    [Fact]
    public async Task PublishingMakesTheLocationsKeepsTheUsedOnesAndStaysInHistory()
    {
        await browser.LoginAsync("admin@example.com");
        await SaveAsync(Layout(), 0);

        var preview = (await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/preview", new JsonObject { ["layout"] = Layout() })).Body!;
        Assert.True(preview["canPublish"]!.GetValue<bool>());
        Assert.Equal((5 + 7, "[]", 2), (preview["change"]!["added"]!.AsArray().Count, preview["change"]!["removed"]!.ToJsonString(), preview["change"]!["kept"]!.GetValue<int>()));

        var published = await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        Assert.Equal(HttpStatusCode.OK, published.Status);
        Assert.Equal((1, 14, "Șef Test"), (published.Body!["version"]!["number"]!.GetValue<int>(), published.Body["version"]!["locations"]!.GetValue<int>(), published.Body["version"]!["publishedBy"]!.GetValue<string>()));

        Assert.Equal(14 + 2, await database.QueryAsync(db => db.Locations.CountAsync())); // cu recepția și expedierea
        var locations = await PageAsync("/warehouse/locations");
        Assert.Contains("A-03-2", locations, StringComparison.Ordinal);
        Assert.Contains("B-04-2", locations, StringComparison.Ordinal);
        Assert.Equal(1, await database.QueryAsync(db => db.History.CountAsync(h => h.Action == "layout.published" && h.Subject == "v1" && h.UserName == "Șef Test")));
        Assert.Contains("14 locații · 12 noi, 0 scoase", await PageAsync("/history?date=2026-11-18"), StringComparison.Ordinal);

        var read = (await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout")).Body!;
        Assert.Equal((false, 1), (read["changed"]!.GetValue<bool>(), read["published"]!["number"]!.GetValue<int>()));
        var versions = (await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout/versions")).Body!["versions"]!.AsArray();
        Assert.Equal(1, Assert.Single(versions)!["number"]!.GetValue<int>());
        var version = (await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout/versions/1")).Body!["version"]!;
        Assert.Equal(["A", "B"], Rows(version["layout"]!));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Get, "/api/warehouse/layout/versions/7")).Status);
    }

    [Fact]
    public async Task ShelvesAndFloorStackingArePublishedLikeRacksAndShowTheirKind()
    {
        await browser.LoginAsync("admin@example.com");
        var layout = Layout();
        var racks = layout["racks"]!.AsArray();
        racks[0] = new JsonObject
        {
            ["id"] = "rack-A", ["row"] = "A", ["type"] = "shelf", ["x"] = 3_000, ["z"] = 4_000, ["rotation"] = 0, ["depth"] = 600, ["height"] = 1_300,
            ["bays"] = new JsonArray([.. Enumerable.Repeat(0, 3).Select(_ => (JsonNode)new JsonObject { ["width"] = 1_000 })]),
            ["levels"] = new JsonArray([.. Enumerable.Range(0, 3).Select(l => (JsonNode)new JsonObject { ["elevation"] = 100 + (l * 400) })]),
        };
        racks[1] = new JsonObject
        {
            ["id"] = "rack-B", ["row"] = "B", ["type"] = "floor", ["x"] = 3_000, ["z"] = 4_700, ["rotation"] = 180, ["depth"] = 1_200, ["height"] = 2_600,
            ["bays"] = new JsonArray([.. Enumerable.Repeat(0, 4).Select(_ => (JsonNode)new JsonObject { ["width"] = 1_300 })]),
            ["levels"] = new JsonArray(new JsonObject { ["elevation"] = 0 }, new JsonObject { ["elevation"] = 1_300 }),
        };
        var saved = await SaveAsync(layout, 0);
        Assert.True(saved.Status == HttpStatusCode.OK, saved.Text);

        var published = await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        Assert.True(published.Status == HttpStatusCode.OK, published.Text);
        Assert.Equal((3 * 3) + (4 * 2), published.Body!["version"]!["locations"]!.GetValue<int>());

        var map = WebUtility.HtmlDecode(await PageAsync("/warehouse/locations"));
        Assert.Contains("Polițe · 3 coloane · 3 niveluri", map, StringComparison.Ordinal);
        Assert.Contains("Stivuire la sol · 4 locuri · 2 niveluri", map, StringComparison.Ordinal);
        Assert.Contains("Rândul B · locul 01", WebUtility.HtmlDecode(await PageAsync("/warehouse/labels?rows=B")), StringComparison.Ordinal);
        Assert.Contains("Rândul A · coloana 01", WebUtility.HtmlDecode(await PageAsync("/warehouse/labels?rows=A")), StringComparison.Ordinal);
        Assert.Equal(["shelf", "floor"], Scene(await PageAsync("/warehouse/locations?view=3d"))["layout"]!["racks"]!.AsArray().Select(r => r!["type"]!.GetValue<string>()));

        // un fel necunoscut nu intră nici în ciornă
        racks[1]!["type"] = "drive-in";
        var refused = await SaveAsync(layout, 1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal("Felul raftului nu e cunoscut.", refused.Body!["errors"]!["racks[1].type"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task ADraftSavedMeanwhileIsNotOverwrittenNorPublished()
    {
        await browser.LoginAsync("admin@example.com");
        await SaveAsync(Layout(), 0);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(Layout(), 1)).Status);

        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(Layout(), 1)).Status); // a doua fereastră
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(Layout(), 0)).Status); // „prima” ciornă, făcută între timp
        Assert.Equal(HttpStatusCode.Conflict, (await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 })).Status);
        Assert.Equal(3, await database.QueryAsync(db => db.Locations.CountAsync()));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 2 })).Status);
    }

    [Fact]
    public async Task ARackWithGoodsCannotLeaveTheLayout()
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IWarehouseRepository>().RecordAsync(
                new StockMove(app.Clock.GetLocalNow(), MoveKind.Receipt, "SKU-1", "Tricouri din bumbac", "BUC", 20, null, "B-04-2", "AVZ-1", "Ana Test"));
        }
        await browser.LoginAsync("admin@example.com");
        var onlyA = Layout(includeB: false);
        await SaveAsync(onlyA, 0);

        var preview = (await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/preview", new JsonObject { ["layout"] = onlyA.DeepClone() })).Body!;
        Assert.False(preview["canPublish"]!.GetValue<bool>());
        Assert.Equal("""[{"code":"B-04-2","stock":[{"product":"SKU-1","name":"Tricouri din bumbac","quantity":20,"unit":"BUC"}]}]""", preview["change"]!["inUse"]!.ToJsonString());

        var refused = await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal(
            "Configurația nu s-a publicat: locațiile scoase B-04-2 au încă marfă. Mut-o întâi pe alte rafturi.",
            refused.Body!["detail"]!.GetValue<string>());
        Assert.Equal("B-04-2", refused.Body["inUse"]![0]!["code"]!.GetValue<string>());
        Assert.Equal(3, await database.QueryAsync(db => db.Locations.CountAsync())); // nimic schimbat
        Assert.Equal(0, await database.QueryAsync(db => db.Layouts.CountAsync(l => l.Number > 0)));
    }

    [Fact]
    public async Task ABrokenDocumentIsRefusedWithTheFieldsAndAnIncompleteOneWithBadRequest()
    {
        await browser.LoginAsync("admin@example.com");
        var twice = Layout();
        twice["racks"]![1]!["row"] = "A";

        var refused = await SaveAsync(twice, 0);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
        Assert.Equal("Ciorna nu s-a salvat: Rândul A apare de două ori.", refused.Body!["detail"]!.GetValue<string>());
        Assert.Equal("Rândul A apare de două ori.", refused.Body["errors"]!["racks[1]"]![0]!.GetValue<string>());

        var overlapping = Layout();
        overlapping["racks"]![1]!["z"] = 4_000;
        var issues = (await SaveAsync(overlapping, 0)).Body!["issues"]!.AsArray(); // se salvează: publicarea o oprește
        Assert.Contains(issues, issue => issue!["field"]!.GetValue<string>() == "racks[0]" && issue["message"]!.GetValue<string>() == "Rândul A se suprapune cu rândul B.");
        var publish = await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, publish.Status);
        Assert.NotNull(publish.Body!["errors"]!["racks[0]"]);

        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(new JsonObject { ["racks"] = new JsonArray() }, 1)).Status); // fără hală
    }

    [Fact]
    public async Task TheLocationsPageDrawsTheWarehouseIn3dWithItsStockAndSearch()
    {
        await PutAsync("SKU-1", "Tricouri din bumbac", 20, "A-01-1");
        await browser.LoginAsync("dispecer@example.com");
        await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Raft deteriorat" });

        var page = await PageAsync("/warehouse/locations?view=3d");
        Assert.Contains("aria-current=\"page\">3D</a>", page, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"view\" value=\"3d\">", page, StringComparison.Ordinal); // căutarea rămâne în 3D
        Assert.DoesNotContain("rack-cell", page, StringComparison.Ordinal); // fără harta rafturilor
        var scene = Scene(page);
        Assert.Null(scene["version"]); // configurația de pornire, din locațiile de acum
        Assert.Equal(["A", "B"], Rows(scene["layout"]!));
        Assert.Equal(
            """{"A-01-1":{"blocked":null,"class":null,"fill":null,"fillText":null,"stock":[{"code":"SKU-1","name":"Tricouri din bumbac","quantity":"20","amount":20,"unit":"BUC","lots":[]}]},"B-04-2":{"blocked":"Raft deteriorat","class":null,"fill":null,"fillText":null,"stock":[]}}""",
            scene["locations"]!.ToJsonString());
        Assert.Equal(("[]", 0, null), (scene["outside"]!.ToJsonString(), scene["areas"]!["receiving"]!.GetValue<int>(), scene["matches"]));

        var found = Scene(await PageAsync("/warehouse/locations?view=3d&q=sku-1"));
        Assert.Equal("""["A-01-1"]""", found["matches"]!.ToJsonString());
        Assert.Equal("[]", Scene(await PageAsync("/warehouse/locations?view=3d&q=nimic"))["matches"]!.ToJsonString());

        var map = await PageAsync("/warehouse/locations");
        Assert.Contains("aria-current=\"page\">Hartă</a>", map, StringComparison.Ordinal);
        Assert.Contains("rack-cell", map, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ref=\"scene\"", map, StringComparison.Ordinal);
    }

    [Fact]
    public async Task In3dTheGoodsShowTheirClassAndEmptyRacksTheClassOfTheirRow()
    {
        await browser.LoginAsync("admin@example.com");
        var layout = Layout();
        layout["storageClasses"] = new JsonArray(
            new JsonObject { ["id"] = "farma", ["name"] = "Farma", ["color"] = "#0d9488", ["prefixes"] = new JsonArray("PH-") },
            new JsonObject { ["id"] = "retail", ["name"] = "Retail", ["color"] = "#92400e", ["mode"] = "exclusive" });
        layout["racks"]![0]!["storageClass"] = "retail";
        layout["racks"]![1]!["storageClass"] = "retail";
        await SaveAsync(layout, 0);
        await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });
        await PutAsync("PH-104", "Vitamina C", 3, "A-02-1");
        await browser.JsonAsync(HttpMethod.Post, "/api/locations/B-04-2/block", new JsonObject { ["reason"] = "Inventar" });

        var scene = Scene(await PageAsync("/warehouse/locations?view=3d"));

        Assert.Equal(1, scene["version"]!.GetValue<int>());
        Assert.Equal("farma", scene["locations"]!["A-02-1"]!["class"]!.GetValue<string>()); // marfa, nu rândul
        Assert.Equal("retail", scene["locations"]!["B-04-2"]!["class"]!.GetValue<string>()); // goală: clasa rândului
        Assert.Equal("exclusive", scene["layout"]!["storageClasses"]![1]!["mode"]!.GetValue<string>());
    }

    [Fact]
    public async Task TheEditorPageShowsTheDraftToEveryoneAndLetsOnlyTheAdminChangeIt()
    {
        await browser.LoginAsync("dispecer@example.com");
        var readOnly = await PageAsync("/warehouse/layout");
        Assert.Contains("data-can-edit=\"false\"", readOnly, StringComparison.Ordinal);
        Assert.Contains("Configurația depozitului o poate schimba doar un administrator.", readOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("data-action=\"publish\"", readOnly, StringComparison.Ordinal);
        var state = State(readOnly);
        Assert.Equal((0, false), (state["draft"]!["revision"]!.GetValue<int>(), state["canEdit"]!.GetValue<bool>()));
        Assert.Equal(["A", "B"], Rows(state["draft"]!["layout"]!)); // configurația de pornire
        Assert.Equal("[1,2,3,4]", state["docks"]!.ToJsonString()); // rampele de la Sosiri

        await browser.LoginAsync("admin@example.com");
        await SaveAsync(Layout(), 0);
        var editor = await PageAsync("/warehouse/layout");
        Assert.Contains("data-can-edit=\"true\"", editor, StringComparison.Ordinal);
        Assert.Contains("data-action=\"publish\"", editor, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/layout\"", editor, StringComparison.Ordinal); // în meniu
        state = State(editor);
        Assert.Equal((1, true, "[]"), (state["draft"]!["revision"]!.GetValue<int>(), state["canEdit"]!.GetValue<bool>(), state["issues"]!.ToJsonString()));
    }

    [Fact]
    public async Task GoodsOnARowOfAnotherClassNeedSomeoneAndTheBusiestRowsShowIn3d()
    {
        await browser.LoginAsync("admin@example.com");
        var layout = Layout();
        layout["storageClasses"] = new JsonArray(new JsonObject { ["id"] = "farma", ["name"] = "Farma", ["color"] = "#0d9488", ["mode"] = "exclusive", ["prefixes"] = new JsonArray("PH-") });
        layout["racks"]![1]!["storageClass"] = "farma";
        await SaveAsync(layout, 0);
        await browser.JsonAsync(HttpMethod.Post, "/api/warehouse/layout/publish", new JsonObject { ["revision"] = 1 });

        // marfă pusă pe B înainte ca B să fie doar pentru Farma, și o culegere din A
        await PutAsync("SKU-1", "Tricouri din bumbac", 20, "B-04-2");
        await PutAsync("SKU-2", "Prosoape", 5, "A-01-1");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IWarehouseRepository>().RecordAsync(
                new StockMove(app.Clock.GetLocalNow(), MoveKind.Pick, "SKU-2", "Prosoape", "BUC", 2, "A-01-1", null, "CMD-1", "Ana Test"));
        }

        var items = (await browser.JsonAsync(HttpMethod.Get, "/api/attention")).Body!["items"]!.AsArray();
        var misplaced = items.Single(item => item!["key"]!.GetValue<string>() == "warehouse.class")!;
        Assert.Equal(
            ("warning", "Tricouri din bumbac e pe un raft doar pentru Farma", "Raftul B-04-2: mută marfa pe un raft potrivit.", "warehouse/locations?view=3d&q=B-04-2"),
            (misplaced["severity"]!.GetValue<string>(), misplaced["title"]!.GetValue<string>(), misplaced["detail"]!.GetValue<string>(), misplaced["url"]!.GetValue<string>()));

        // pe rândul exclusiv nu se mai pune altă marfă
        var refused = await browser.JsonAsync(HttpMethod.Post, "/api/stock/putaway", new JsonObject { ["product"] = "SKU-1", ["quantity"] = 1, ["location"] = "B-01-1" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);

        var scene = Scene(await PageAsync("/warehouse/locations?view=3d"));
        Assert.Equal(("""{"A-01-1":1}""", 30), (scene["activity"]!.ToJsonString(), scene["activityDays"]!.GetValue<int>()));
    }

    /// <summary>Starea editorului din pagină (Warehouse/LayoutJson).</summary>
    private static JsonNode State(string page) =>
        JsonNode.Parse(Regex.Match(page, """<script type="application/json" data-ref="state">(.*?)</script>""", RegexOptions.Singleline).Groups[1].Value)!;

    private async Task PutAsync(string product, string name, decimal quantity, string location)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IWarehouseRepository>().RecordAsync(
            new StockMove(app.Clock.GetLocalNow(), MoveKind.Receipt, product, name, "BUC", quantity, null, location, "AVZ-1", "Ana Test"));
    }

    /// <summary>JSON-ul scenei 3D din pagină (Warehouse/LocationsScene).</summary>
    private static JsonNode Scene(string page) =>
        JsonNode.Parse(Regex.Match(page, """<script type="application/json" data-ref="scene">(.*?)</script>""", RegexOptions.Singleline).Groups[1].Value)!;

    private Task<JsonAnswer> SaveAsync(JsonNode layout, int revision) =>
        browser.JsonAsync(HttpMethod.Put, "/api/warehouse/layout/draft", new JsonObject { ["layout"] = layout.DeepClone(), ["revision"] = revision });

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static List<string> Rows(JsonNode layout) => [.. layout["racks"]!.AsArray().Select(rack => rack!["row"]!.GetValue<string>())];

    /// <summary>
    /// Hala de 30 × 20 m: rândul A (3 coloane × 2 niveluri, fața spre nord) și, spate în spate cu
    /// el, rândul B (4 × 2, fața spre sud), cu culoarele libere în față.
    /// </summary>
    private static JsonObject Layout(bool includeB = true)
    {
        static JsonObject Rack(string row, int bays, int z, int rotation) => new()
        {
            ["id"] = $"rack-{row}",
            ["row"] = row,
            ["x"] = 3_000,
            ["z"] = z,
            ["rotation"] = rotation,
            ["depth"] = 1_000,
            ["height"] = 3_500,
            ["bays"] = new JsonArray([.. Enumerable.Repeat(0, bays).Select(_ => (JsonNode)new JsonObject { ["width"] = 1_800 })]),
            ["levels"] = new JsonArray(new JsonObject { ["elevation"] = 150 }, new JsonObject { ["elevation"] = 1_650 }),
        };

        var racks = new JsonArray(Rack("A", 3, 4_000, 0));
        if (includeB)
        {
            racks.Add(Rack("B", 4, 5_000, 180));
        }

        return new JsonObject
        {
            ["version"] = 1,
            ["building"] = new JsonObject { ["length"] = 30_000, ["width"] = 20_000, ["height"] = 8_000 },
            ["racks"] = racks,
            ["docks"] = new JsonArray(new JsonObject { ["id"] = "d1", ["number"] = 1, ["wall"] = "E", ["offset"] = 5_000, ["width"] = 3_500 }),
        };
    }
}
