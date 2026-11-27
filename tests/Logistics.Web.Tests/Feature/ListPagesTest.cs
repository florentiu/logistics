using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Logistics.Domain.Containers;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Warehouse;
using Logistics.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Feature;

/// <summary>
/// Listele lungi, pe pagini de câte 50, prin HTTP: Stoc, Depozitare, Produse, Mișcări, Sosiri,
/// Neconformități, Containere și Simulări încărcare. Fiecare are 51 de rânduri: prima pagină arată
/// primele 50, a doua pe ultimul, sumarul spune ce rânduri sunt pe pagină, iar adresele paginilor
/// păstrează filtrele.
/// Ferestrele paginării sunt în <see cref="Unit.PagerTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class ListPagesTest(TestDatabase database) : IAsyncLifetime
{
    private const int Rows = 51;

    private readonly TestApp app = new();

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await app.AddUsersAsync();
        browser = app.Browser();
        await browser.LoginAsync("dispecer@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task TheStockIsPagedByProduct()
    {
        await InReceivingAsync();

        var first = await PageAsync("/warehouse");
        Assert.Equal(50, Regex.Count(first, "class=\"stock-code"));
        Assert.Contains("1–50 · 51 din 51 produse", first, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse?page=2\" aria-label=\"Ultima pagină\"", first, StringComparison.Ordinal);

        // căutarea rămâne în adresele paginilor
        var second = await PageAsync("/warehouse?q=produs&page=2");
        Assert.Equal(["P-51"], Regex.Matches(second, "class=\"stock-code[^>]*>([^<]+)<").Select(m => m.Groups[1].Value));
        Assert.Contains("51–51 · 51 din 51 produse", second, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse?q=produs&amp;page=1\" aria-label=\"Prima pagină\"", second, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePutawayListIsPagedOldestFirst()
    {
        await InReceivingAsync();

        var first = await PageAsync("/warehouse/putaway");
        Assert.Equal(50, Regex.Count(first, "data-action=\"putaway\""));
        Assert.Contains("1–50 · 51 produse așteaptă în zona de recepție", first, StringComparison.Ordinal);

        var second = await PageAsync("/warehouse/putaway?page=2");
        Assert.Equal(["P-51"], Regex.Matches(second, "<tr data-product=\"([^\"]+)\"").Select(m => m.Groups[1].Value));
    }

    [Fact]
    public async Task TheProductsArePagedInsteadOfCut()
    {
        await InReceivingAsync();

        var first = WebUtility.HtmlDecode(await PageAsync("/warehouse/products"));
        Assert.Equal(50, Regex.Count(first, "data-action=\"edit\""));
        Assert.Contains("1–50 · 51 produse", first, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/products?page=2\"", first, StringComparison.Ordinal);

        var second = WebUtility.HtmlDecode(await PageAsync("/warehouse/products?missing=1&page=2"));
        Assert.Equal(1, Regex.Count(second, "data-action=\"edit\""));
        Assert.Contains("<span class=\"mono\">P-51</span>", second, StringComparison.Ordinal);
        Assert.Contains("href=\"/warehouse/products?missing=1&page=1\"", second, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMovesOfTheDayArePagedNewestFirst()
    {
        // P-01 e cea mai nouă mișcare, P-51 cea mai veche
        var now = app.Clock.GetLocalNow();
        await database.ChangeAsync(db =>
        {
            db.StockMoves.AddRange(Enumerable.Range(1, Rows).Select(i => new StockMoveRow
            {
                At = now.AddMinutes(-i),
                Kind = MoveKind.Receipt.Value,
                ProductCode = $"P-{i:D2}",
                ProductName = $"Produs {i}",
                Unit = "BUC",
                Quantity = 1,
                ToLocation = Location.ReceivingCode,
                Reference = $"AVZ-{i}",
                UserName = "Ana Test",
            }));
            return db.SaveChangesAsync();
        });

        var first = await browser.GetJsonAsync("/api/warehouse/moves");
        Assert.Equal(50, first["moves"]!.AsArray().Count);
        Assert.Equal(("P-01", 51, 1, 50), (first["moves"]![0]!["productCode"]!.GetValue<string>(), first["found"]!.GetValue<int>(), first["page"]!.GetValue<int>(), first["perPage"]!.GetValue<int>()));

        var second = await browser.GetJsonAsync("/api/warehouse/moves?date=2026-11-18&kind=receipt&page=2");
        Assert.Equal(["P-51"], second["moves"]!.AsArray().Select(m => m!["productCode"]!.GetValue<string>()));
        Assert.Equal((2, 51), (second["page"]!.GetValue<int>(), second["found"]!.GetValue<int>()));
    }

    [Fact]
    public async Task TheArrivalsOfTheDayArePaged()
    {
        var arrivals = app.Services.GetRequiredService<IArrivalRepository>();
        for (var i = 1; i <= Rows; i++)
        {
            await arrivals.SaveAsync(Announced(i));
        }

        var first = await browser.GetJsonAsync("/api/arrivals");
        Assert.Equal(50, first["arrivals"]!.AsArray().Count);
        Assert.Equal((51, 51, 50), (first["found"]!.GetValue<int>(), first["total"]!.GetValue<int>(), first["perPage"]!.GetValue<int>()));
        Assert.Equal(51, first["statuses"]!.AsArray().Single(s => s!["value"]!.GetValue<string>() == "scheduled")!["count"]!.GetValue<int>()); // stările numără toată ziua

        var second = await browser.GetJsonAsync("/api/arrivals?date=2026-11-18&status=scheduled&page=2");
        Assert.Equal(["AVZ-51"], second["arrivals"]!.AsArray().Select(a => a!["number"]!.GetValue<string>()));
        Assert.Equal(2, second["page"]!.GetValue<int>());
    }

    [Fact]
    public async Task TheArrivalsWithDifferencesArePaged()
    {
        var arrivals = app.Services.GetRequiredService<IArrivalRepository>();
        var at = RomanianClock.At(new DateTime(2026, 11, 18, 12, 0, 0));
        for (var i = 1; i <= Rows; i++)
        {
            // fiecare recepționată cu un produs lipsă, unul după altul
            await arrivals.SaveAsync(Announced(i)
                .CheckIn("B 1 ABC", at)
                .DockAt(1, at)
                .Receive(new Dictionary<string, LineCount> { ["SKU-1"] = new(9, 0) }, at.AddMinutes(i)));
        }

        var first = await PageAsync("/inbound/issues");
        Assert.Equal(50, Regex.Count(first, "data-action=\"resolve\""));
        Assert.Contains("1–50 · 51 de sosiri cu diferențe nelămurite", first, StringComparison.Ordinal);

        var second = await PageAsync("/inbound/issues?q=avz&page=2");
        Assert.Equal(1, Regex.Count(second, "data-action=\"resolve\""));
        Assert.Contains("51–51 · 51 din 51 de sosiri cu diferențe nelămurite", second, StringComparison.Ordinal);
        Assert.Contains("href=\"/inbound/issues?q=avz&amp;page=1\"", second, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheContainersArePaged()
    {
        var containers = app.Services.GetRequiredService<IContainerRepository>();
        var at = app.Clock.GetLocalNow();
        for (var serial = 1; serial <= Rows; serial++)
        {
            await containers.SaveAsync(TrackedContainer.New(Valid(serial), "Ana Test", at));
        }

        var first = await PageAsync("/containers");
        Assert.Equal(50, Regex.Count(first, "<tr data-container="));
        Assert.Contains("1–50 · 51 de containere urmărite", first, StringComparison.Ordinal);

        var second = await PageAsync("/containers?page=2");
        Assert.Equal([Valid(Rows).Value], Regex.Matches(second, "<tr data-container=\"([^\"]+)\"").Select(m => m.Groups[1].Value));
    }

    [Fact]
    public async Task TheLoadPlansArePagedNewestFirst()
    {
        for (var i = 1; i <= Rows; i++)
        {
            var created = await browser.JsonAsync(HttpMethod.Post, "/api/load-plans", new JsonObject { ["name"] = $"Simulare {i}", ["space"] = "40hc" });
            Assert.True(created.Status == HttpStatusCode.OK, created.Text);
        }

        var first = await PageAsync("/load-plans");
        Assert.Equal(50, Regex.Count(first, "href=\"/load-plans/\\d+\""));
        Assert.Contains("1–50 · 51 de simulări", first, StringComparison.Ordinal);

        var second = await PageAsync("/load-plans?page=2");
        Assert.Equal(["Simulare 1"], Regex.Matches(second, "href=\"/load-plans/\\d+\">([^<]+)<").Select(m => m.Groups[1].Value));
    }

    // 51 de produse în zona de recepție, P-01 cel mai vechi
    private Task InReceivingAsync()
    {
        var now = app.Clock.GetLocalNow();

        return database.ChangeAsync(db =>
        {
            db.Stock.AddRange(Enumerable.Range(1, Rows).Select(i => new StockRow
            {
                Location = Location.ReceivingCode,
                ProductCode = $"P-{i:D2}",
                ProductName = $"Produs {i}",
                Unit = "BUC",
                Quantity = 10,
                Since = now.AddMinutes(i - 100),
            }));
            return db.SaveChangesAsync();
        });
    }

    // un aviz programat azi, câte unul pe minut de la 08:00 (AVZ-1 primul)
    private static Arrival Announced(int i) => Arrival.Announce(
        $"AVZ-{i}", "Textil Prod SRL", null, RomanianClock.At(new DateTime(2026, 11, 18, 8, 0, 0)).AddMinutes(i), 60, 1, null,
        [new ArrivalLine("SKU-1", "Tricouri din bumbac", "BUC", 10)],
        RomanianClock.At(new DateTime(2026, 11, 17, 15, 0, 0)));

    // codul de container cu seria dată și cifra de control care i se potrivește
    private static ContainerNumber Valid(int serial) =>
        Enumerable.Range(0, 10).Select(digit => $"TSTU{serial:D6}{digit}").Select(Parsed).OfType<ContainerNumber>().First();

    private static ContainerNumber? Parsed(string text)
    {
        try
        {
            return ContainerNumber.Parse(text);
        }
        catch (InvalidContainerException)
        {
            return null;
        }
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }
}
