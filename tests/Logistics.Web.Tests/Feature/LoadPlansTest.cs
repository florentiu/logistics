using System.Net;
using System.Text.Json.Nodes;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Simulările de încărcare, prin HTTP, ca un dispecer: una nouă dintr-un spațiu standard, marfa și
/// pozițiile salvate (și citite înapoi din bază), o așezare greșită refuzată cu toate problemele,
/// o salvare peste o versiune veche refuzată, ștergerea.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class LoadPlansTest(TestDatabase database) : IAsyncLifetime
{
    private TestApp app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        app = new TestApp();
        await app.AddUsersAsync();
    }

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task ADispatcherSimulatesAContainerAndSavesWhereThePalletsStand()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var created = await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = "Import ianuarie", ["space"] = "40hc" });
        Assert.Equal(HttpStatusCode.OK, created.Status);
        var plan = created.Body!["plan"]!.AsObject();
        var id = plan["id"]!.GetValue<int>();
        Assert.Equal(
            ("Import ianuarie", "40hc", "container", 11_998, 2_286, 26_480, 1),
            (Text(plan["name"]), Text(plan["space"]!["key"]), Text(plan["space"]!["kind"]), Number(plan["space"]!["length"]), Number(plan["space"]!["door"]!["width"]), Number(plan["space"]!["payload"]), Number(plan["version"])));

        // marfa și două poziții: un palet pe podea, altul peste el (amândoi se stivuiesc)
        plan["goods"] = new JsonArray(new JsonObject
        {
            ["id"] = "m1", ["kind"] = "pallet", ["name"] = "Palet EUR", ["length"] = 1_200, ["width"] = 800, ["height"] = 1_000,
            ["weight"] = 450.5, ["stackable"] = true, ["quantity"] = 3,
        });
        plan["placements"] = new JsonArray(
            new JsonObject { ["goods"] = "m1", ["x"] = 0, ["y"] = 0, ["z"] = 0 },
            new JsonObject { ["goods"] = "m1", ["x"] = 0, ["y"] = 1_000, ["z"] = 0, ["turned"] = false });
        var saved = await browser.JsonAsync(HttpMethod.Put, $"/api/load-plans/{id}", new JsonObject { ["plan"] = plan.DeepClone() });
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal((2, 2, "Ana Test"), (Number(saved.Body!["plan"]!["version"]), saved.Body["plan"]!["placements"]!.AsArray().Count, Text(saved.Body["plan"]!["savedBy"])));

        // al doilea palet mutat în aer: refuzat, cu motivul; simularea rămâne cum era
        plan["version"] = 2;
        plan["placements"]!.AsArray()[1]!["y"] = 1_500;
        var floating = await browser.JsonAsync(HttpMethod.Put, $"/api/load-plans/{id}", new JsonObject { ["plan"] = plan.DeepClone() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, floating.Status);
        Assert.Equal(["Palet EUR: nu stă pe destulă marfă."], floating.Body!["problems"]!.AsArray().Select(problem => Text(problem)));

        // peste o versiune veche (altă fereastră): 409
        plan["version"] = 1;
        plan["placements"]!.AsArray()[1]!["y"] = 1_000;
        Assert.Equal(HttpStatusCode.Conflict, (await browser.JsonAsync(HttpMethod.Put, $"/api/load-plans/{id}", new JsonObject { ["plan"] = plan.DeepClone() })).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await browser.JsonAsync(HttpMethod.Delete, $"/api/load-plans/{id}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Delete, $"/api/load-plans/{id}")).Status);
    }

    [Fact]
    public async Task TheListShowsHowFullEachPlanIsAndAPlanIsReadBack()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        var older = (await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = "Export", ["space"] = "curtainsider" })).Body!["plan"]!.AsObject();
        var plan = (await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = "Import ianuarie", ["space"] = "20dv" })).Body!["plan"]!.AsObject();
        var id = Number(plan["id"]);
        plan["goods"] = new JsonArray(new JsonObject
        {
            ["id"] = "m1", ["kind"] = "pallet", ["name"] = "Palet EUR", ["length"] = 1_200, ["width"] = 800, ["height"] = 1_000,
            ["weight"] = 450.5, ["stackable"] = false, ["quantity"] = 3, ["product"] = "SKU-1",
        });
        plan["placements"] = new JsonArray(new JsonObject { ["goods"] = "m1", ["x"] = 0, ["y"] = 0, ["z"] = 0, ["turned"] = true });
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, $"/api/load-plans/{id}", new JsonObject { ["plan"] = plan.DeepClone() })).Status);

        // lista: cea salvată mai recent întâi, cu cât din marfă e pusă, volumul și greutatea
        var list = (await browser.JsonAsync(HttpMethod.Get, "/api/load-plans")).Body!;
        Assert.Equal((1, 50, 2), (Number(list["page"]), Number(list["perPage"]), Number(list["total"])));
        var first = list["plans"]![0]!;
        Assert.Equal(
            (id, "Import ianuarie", "20dv", "20' DV", 3, 1, 450.5m, "Ana Test"),
            (Number(first["id"]), Text(first["name"]), Text(first["space"]!["key"]), Text(first["space"]!["name"]), Number(first["units"]), Number(first["placed"]), first["placedWeight"]!.GetValue<decimal>(), Text(first["savedBy"])));
        Assert.Equal(1_200d * 800 * 1_000 / (5_867d * 2_330 * 2_350), first["placedVolumeRatio"]!.GetValue<double>(), 6);
        Assert.Equal((Number(older["id"]), 0, 0), (Number(list["plans"]![1]!["id"]), Number(list["plans"]![1]!["units"]), Number(list["plans"]![1]!["placed"])));

        // o simulare, cum s-a salvat: marfa (cu produsul din fișe) și pozițiile
        var read = (await browser.JsonAsync(HttpMethod.Get, $"/api/load-plans/{id}")).Body!["plan"]!;
        Assert.Equal(
            (2, "SKU-1", true, 2_286),
            (Number(read["version"]), Text(read["goods"]![0]!["product"]), read["placements"]![0]!["turned"]!.GetValue<bool>(), Number(read["space"]!["door"]!["width"])));

        var missing = await browser.JsonAsync(HttpMethod.Get, "/api/load-plans/999999");
        Assert.Equal((HttpStatusCode.NotFound, "Simularea nu mai există: poate a șters-o cineva."), (missing.Status, Text(missing.Body!["detail"])));
    }

    [Fact]
    public async Task TheStandardSpacesComeWithTheirStartingValues()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var spaces = (await browser.JsonAsync(HttpMethod.Get, "/api/load-plans/spaces")).Body!["spaces"]!.AsArray();
        Assert.Equal(
            ["20dv", "40dv", "40hc", "45hc", "20rf", "40rh", "curtainsider", "mega", "reefer-trailer"],
            spaces.Select(space => Text(space!["key"])));
        var curtain = spaces.Single(space => Text(space!["key"]) == "curtainsider")!;
        Assert.Equal(("truck", "curtain", 24_700), (Text(curtain["kind"]), Text(curtain["body"]), Number(curtain["payload"])));
        Assert.Null(curtain["door"]); // marfa intră și pe lateral
        Assert.Null(spaces.Single(space => Text(space!["key"]) == "20rf")!["payload"]); // tara reefer-ului nu e în surse
    }

    [Fact]
    public async Task ANewPlanNeedsANameAndAStandardSpace()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");

        var unnamed = await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = " ", ["space"] = "20dv" });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Numele simulării are 1–120 de caractere."), (unnamed.Status, Text(unnamed.Body!["detail"])));

        var unknown = await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = "X", ["space"] = "53hc" });
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Alege containerul sau camionul."), (unknown.Status, Text(unknown.Body!["detail"])));
    }

    [Fact]
    public async Task TheProductsComeFromTheirSheetsWithTheWholePallet()
    {
        using var browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
        var sheet = new JsonObject
        {
            ["name"] = "Tricouri bumbac", ["unit"] = "BUC", ["palletLength"] = 1_200, ["palletWidth"] = 800, ["palletHeight"] = 1_400,
            ["palletWeight"] = 520.5, ["perPallet"] = 240, ["stackable"] = true,
        };
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", sheet)).Status);
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-2", new JsonObject { ["name"] = "Prosoape", ["unit"] = "BUC", ["perPallet"] = 60 })).Status);

        var found = await browser.JsonAsync(HttpMethod.Get, "/api/load-plans/products?q=tricouri");
        var product = Assert.Single(found.Body!["products"]!.AsArray())!;
        Assert.Equal(
            ("SKU-1", 1_200, 800, 1_400, 520.5m, true, "Palet 1.200 × 800 × 1.400 mm · 520,5 kg · 240 pe palet · se stivuiește"),
            (Text(product["code"]), Number(product["palletLength"]), Number(product["palletWidth"]), Number(product["palletHeight"]), product["palletWeight"]!.GetValue<decimal>(), product["stackable"]!.GetValue<bool>(), Text(product["summary"])));
        Assert.Empty((await browser.JsonAsync(HttpMethod.Get, "/api/load-plans/products?q=prosoape")).Body!["products"]!.AsArray()); // fără paletul complet
    }

    private static string Text(JsonNode? node) => node!.GetValue<string>();

    private static int Number(JsonNode? node) => node!.GetValue<int>();
}
