using System.Net;
using System.Text.Json.Nodes;
using Logistics.Web.Tests.Support;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Simulările de încărcare, prin HTTP, ca un dispecer: una nouă dintr-un spațiu standard, marfa și
/// pozițiile salvate (și citite înapoi din bază), o așezare greșită refuzată cu toate problemele,
/// o salvare peste o versiune veche refuzată, ștergerea; lista și editorul se deschid.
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

        var list = await PageAsync(browser, "/load-plans");
        Assert.Contains("Import ianuarie", list, StringComparison.Ordinal);
        Assert.Contains("2 din 3 bucăți", list, StringComparison.Ordinal);
        var editor = await PageAsync(browser, $"/load-plans/{id}");
        Assert.Contains($"data-module=\"load-plans\" data-plan=\"{id}\"", editor, StringComparison.Ordinal);
        Assert.Contains("\"weight\":450.5", editor, StringComparison.Ordinal);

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
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/load-plans/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Delete, $"/api/load-plans/{id}")).Status);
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

        Assert.Contains("Nicio simulare încă.", await PageAsync(browser, "/load-plans"), StringComparison.Ordinal);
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

    private static async Task<string> PageAsync(TestBrowser browser, string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }
}
