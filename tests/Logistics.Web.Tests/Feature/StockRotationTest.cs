using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Regula de rotație a stocului, prin HTTP și în bază: aleasă pe fișa produsului (sau, fără ea, cea
/// din Setări), arătată pe pagina Produse, folosită de lista de culegere și de lotul care pleacă de
/// pe raft la cules.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class StockRotationTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    private string order = "";

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
        await app.AddUsersAsync();

        var warehouse = app.Services.GetRequiredService<IWarehouseRepository>();
        foreach (var location in new[] { Location.Receiving(), Location.Dispatch(), Location.Rack("A", 1, 1), Location.Rack("A", 2, 1) })
        {
            await warehouse.SaveLocationAsync(location);
        }
        // pe A-01-1: un lot vechi care expiră târziu și unul nou care expiră curând; pe A-02-1, cel mai nou
        await ShelveAsync(warehouse, 5, "A-01-1", new DateTime(2026, 11, 1, 10, 0, 0), "L-VECHI", new DateOnly(2027, 6, 30));
        await ShelveAsync(warehouse, 5, "A-01-1", new DateTime(2026, 11, 10, 10, 0, 0), "L-CURAND", new DateOnly(2026, 12, 31));
        await ShelveAsync(warehouse, 20, "A-02-1", new DateTime(2026, 11, 17, 10, 0, 0), "L-NOU", new DateOnly(2027, 3, 31));

        order = await database.QueryAsync(db => db.Orders.OrderByDescending(o => o.ReceivedAt).Select(o => o.Number).FirstAsync());
        await database.ChangeAsync(db => db.Orders.Where(o => o.Number == order).ExecuteUpdateAsync(set => set.SetProperty(o => o.Lines, """[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":4}]""")));

        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task TheRuleOnTheSheetDecidesWhatIsPicked()
    {
        // fără regulă pe fișă: cea din Setări (FEFO), pe pagina Produse
        var before = await browser.GetJsonAsync("/api/products");
        Assert.Equal("fefo", before["default"]!["key"]!.GetValue<string>());
        Assert.Equal(("FEFO", false), Rotation(before, "SKU-1")); // implicită
        Assert.Contains(before["rotations"]!.AsArray(), rule => rule!["key"]!.GetValue<string>() == "fewest-stops");

        var wrong = await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["rotation"] = "lilo" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.Status);
        Assert.Equal("Regula de rotație „lilo” nu există (una dintre: fefo, fifo, lifo, fewest-stops, empty-first, at-hand).", wrong.Body!["detail"]!.GetValue<string>());

        var saved = await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["rotation"] = "FIFO" });
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal("fifo", saved.Body!["product"]!["rotation"]!.GetValue<string>());
        Assert.Equal("fifo", await database.QueryAsync(db => db.ProductSheets.Where(p => p.Code == "SKU-1").Select(p => p.Rotation).SingleAsync()));
        Assert.Equal(("FIFO", true), Rotation(await browser.GetJsonAsync("/api/products"), "SKU-1")); // a fișei
        Assert.Contains("\r\nSKU-1;Tricouri din bumbac;BUC;;;;;;;fifo\r\n", await (await browser.GetAsync("/api/products.csv")).Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // FIFO: de pe A-01-1, din lotul cel mai vechi, deși cel nou expiră mai repede
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Status);
        var id = await database.QueryAsync(db => db.Picks.Where(p => p.OrderNumber == order).Select(p => p.Id).SingleAsync());
        Assert.Equal(["A-01-1"], await database.QueryAsync(db => db.PickLines.Where(l => l.PickId == id).Select(l => l.Location).ToListAsync()));
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, $"/api/picks/{id}/pick")).Status);
        Assert.Equal(
            [("L-VECHI", 4m)],
            (await database.QueryAsync(db => db.Stock.Where(s => s.Location == Location.DispatchCode).Select(s => new { s.Batch, s.Quantity }).ToListAsync())).Select(s => (s.Batch, s.Quantity)));
    }

    [Fact]
    public async Task LifoTakesTheNewestRack()
    {
        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Put, "/api/products/SKU-1", new JsonObject { ["rotation"] = "lifo" })).Status);

        Assert.Equal(HttpStatusCode.OK, (await browser.JsonAsync(HttpMethod.Post, "/api/picks/prepare")).Status);
        Assert.Equal(["A-02-1"], await database.QueryAsync(db => db.PickLines.Select(l => l.Location).ToListAsync()));
    }

    private static async Task ShelveAsync(IWarehouseRepository warehouse, decimal quantity, string rack, DateTime at, string batch, DateOnly expires)
    {
        var when = RomanianClock.At(at);
        await warehouse.RecordAsync(new StockMove(when, MoveKind.Receipt, "SKU-1", "Tricouri din bumbac", "BUC", quantity, null, Location.ReceivingCode, "AVZ-1", "Ana Test", batch, expires));
        await warehouse.RecordAsync(new StockMove(when, MoveKind.Putaway, "SKU-1", "Tricouri din bumbac", "BUC", quantity, Location.ReceivingCode, rack, "AVZ-1", "Ana Test", batch, expires));
    }

    /// <summary>Regula de rotație a unui produs, pe pagina Produse: numele scurt și dacă e a fișei (altfel, cea implicită).</summary>
    private static (string Label, bool Own) Rotation(JsonNode products, string code)
    {
        var product = products["products"]!.AsArray().Single(p => p!["sheet"]!["code"]!.GetValue<string>() == code)!;

        return (product["rotation"]!["label"]!.GetValue<string>(), product["ownRotation"]!.GetValue<bool>());
    }
}
