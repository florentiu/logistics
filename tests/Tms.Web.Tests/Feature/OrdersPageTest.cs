using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Shared;
using Tms.Transport;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Pagina Comenzi, prin HTTP, pe datele fixe (ceasul la 18.11.2026, 17:00): comenzile zilei,
/// cele mai noi întâi, pe pagini, cu totalurile; filtrele (ziua, căutarea, zona, transportul, câte
/// pe pagină) păstrate în paginare; transportul fiecărei comenzi; linkul spre foi. Din
/// <c>AppSmokeTest.php</c> (pagina, căutarea), <c>CompanyModulesTest.php</c> (linkurile) și
/// teste noi. Ferestrele paginării sunt în <see cref="Unit.PagerTest"/>.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed class OrdersPageTest(TestDatabase database) : IAsyncLifetime
{
    private readonly TmsApp app = new();

    private TestBrowser browser = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ResetAsync();
        await database.LoadFixtureAsync();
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
    public async Task TheOrdersOfTheDayArePagedNewestFirstWithTheirTotals()
    {
        var (count, parcels, volume) = await TotalsAsync("2026-11-18");
        Assert.InRange(count, 41, 60); // trei pagini de câte 20
        var newest = await NumbersAsync("2026-11-18");

        var first = await PageAsync("/orders");
        Assert.Contains("<title>Comenzi · TMS</title>", first, StringComparison.Ordinal);
        Assert.Equal(newest.Take(20), Rows(first));
        Assert.Contains($"1–20 din {count} comenzi · {RomanianFormat.Count(parcels)} colete · {RomanianFormat.Number(volume, 1)} m³", first, StringComparison.Ordinal);
        Assert.Contains("<li class=\"page-item disabled\"><span class=\"page-link\">«</span></li>", first, StringComparison.Ordinal);
        Assert.Contains("<li class=\"page-item active\" aria-current=\"page\">\n          <a class=\"page-link\" href=\"/orders?page=1\">1</a>", first, StringComparison.Ordinal);
        Assert.Contains("<a class=\"page-link\" href=\"/orders?page=3\">3</a>", first, StringComparison.Ordinal);
        Assert.Contains("<a class=\"page-link\" href=\"/orders?page=2\" aria-label=\"Pagina următoare\">›</a>", first, StringComparison.Ordinal);
        Assert.Contains("<a class=\"page-link\" href=\"/orders?page=3\" aria-label=\"Ultima pagină\">»</a>", first, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-18\"", first, StringComparison.Ordinal); // azi
        Assert.DoesNotContain("Resetează filtrele", first, StringComparison.Ordinal);

        var last = await PageAsync("/orders?page=3");
        Assert.Equal(newest.Skip(40), Rows(last));
        Assert.Contains($"41–{count} din {count} comenzi", last, StringComparison.Ordinal);
        Assert.Contains("<a class=\"page-link\" href=\"/orders?page=2\" aria-label=\"Pagina anterioară\">‹</a>", last, StringComparison.Ordinal);
        Assert.Contains("<li class=\"page-item disabled\"><span class=\"page-link\">»</span></li>", last, StringComparison.Ordinal);

        // după ultima pagină: niciun rând (ca în Laravel, numerotarea pornește de la pagina cerută)
        var past = await PageAsync("/orders?page=9");
        Assert.Empty(Rows(past));
        Assert.Contains("Nicio comandă pentru filtrele alese.", past, StringComparison.Ordinal);
        Assert.Contains($"161–{count} din {count} comenzi", past, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FiltersAreKeptInThePages()
    {
        var page = await PageAsync("/orders?date=2026-11-17&per_page=50&page=1");
        var (count, _, _) = await TotalsAsync("2026-11-17");
        Assert.Equal(Math.Min(50, count), Rows(page).Count);
        Assert.Contains("<option value=\"50\" selected=\"selected\">50 pe pagină</option>", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/orders?date=2026-11-17&amp;per_page=50&amp;page=2\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"2026-11-17\"", page, StringComparison.Ordinal);

        Assert.Equal(20, Rows(await PageAsync("/orders?date=2026-11-17&per_page=30")).Count); // doar 20, 50 sau 100

        // căutarea: în număr, client și localitate, fără să conteze literele mari
        var client = await database.ValueAsync<string>("SELECT client FROM orders WHERE received_at::date = '2026-11-18' ORDER BY id LIMIT 1");
        var byClient = await PageAsync("/orders?q=" + Uri.EscapeDataString(" " + client!.ToUpperInvariant() + " "));
        Assert.Equal(await NumbersAsync("2026-11-18", "client ILIKE @like", client), Rows(byClient));
        Assert.Contains($"name=\"q\" value=\"{client.ToUpperInvariant()}\"", byClient, StringComparison.Ordinal);

        // zona; una necunoscută e ca lipsă
        var zone = await database.ValueAsync<string>("SELECT zone FROM orders WHERE received_at::date = '2026-11-18' ORDER BY id LIMIT 1");
        var byZone = await PageAsync($"/orders?zone={zone}&per_page=100");
        Assert.Equal(await NumbersAsync("2026-11-18", "zone = @like", zone!), Rows(byZone));
        Assert.Contains($"<option value=\"{zone}\" selected=\"selected\">", byZone, StringComparison.Ordinal);
        Assert.Contains("href=\"/orders?date=2026-11-18&amp;per_page=100\">Resetează filtrele</a>", byZone, StringComparison.Ordinal);
        Assert.Equal(20, Rows(await PageAsync("/orders?zone=nicaieri")).Count);

        // o zi fără comenzi
        var empty = await PageAsync("/orders?date=2026-11-20");
        Assert.Contains("Nicio comandă pentru filtrele alese.", empty, StringComparison.Ordinal);
        Assert.Matches("<span class=\"small text-body-secondary\">\\s*0 comenzi\\s*</span>", empty);
        Assert.DoesNotContain("aria-label=\"Paginare\"", empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachOrderShowsHowItLeaves()
    {
        var plan = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!;
        var fleet = plan["orders"]!.AsArray().Select(o => o!).Where(o => o["method"]!.GetValue<string>() == "flota").Select(o => o["id"]!.GetValue<string>()).ToList();
        Assert.NotEmpty(fleet);

        // transportul, ca filtru: doar comenzile de pe mașinile proprii
        var byMethod = await PageAsync("/orders?method=flota&per_page=100");
        var expected = await NumbersAsync("2026-11-18", "number = ANY(@numbers)", null, [.. fleet]);
        Assert.Equal(expected, Rows(byMethod));
        Assert.Contains("<option value=\"flota\" selected=\"selected\">Flota proprie</option>", byMethod, StringComparison.Ordinal);
        Assert.Contains(
            $"<span class=\"badge method-badge lane-flota\">{Method.Flota.Label}</span>",
            Row(byMethod, expected[0]),
            StringComparison.Ordinal);

        // comenzile intrate după ora limită sunt ale planului de mâine
        var tomorrow = plan["tomorrow"]!.AsArray().Select(o => o!["id"]!.GetValue<string>()).ToList();
        if (tomorrow.Count > 0)
        {
            var row = Row(await PageAsync("/orders?method=maine&per_page=100"), tomorrow[0]);
            Assert.Contains("<span class=\"badge text-bg-light border\">Mâine</span>", row, StringComparison.Ordinal);
            Assert.Contains("Intrată după", row, StringComparison.Ordinal);
        }

        // o zi trecută, fără plan confirmat: nu se știe
        var past = Rows(await PageAsync("/orders?date=2026-11-14"))[0];
        var unknown = Row(await PageAsync("/orders?date=2026-11-14"), past);
        Assert.Contains("<span class=\"cell-muted\">—</span>", unknown, StringComparison.Ordinal);
        Assert.Contains("<span title=\"Planul zilei nu a fost confirmat\">Planul zilei nu a fost confirmat</span>", unknown, StringComparison.Ordinal);

        // un transport fără comenzi (platforma, după ce le mutăm la curier): nicio comandă
        var platform = plan["orders"]!.AsArray().Where(o => o!["method"]!.GetValue<string>() == "platforma").Select(o => (JsonNode?)o!["id"]!.GetValue<string>()).ToArray();
        if (platform.Length > 0)
        {
            await browser.JsonAsync(HttpMethod.Post, "/api/plan/moves", new JsonObject { ["orders"] = new JsonArray(platform), ["target"] = "curier" });
        }
        var none = await PageAsync("/orders?method=platforma");
        Assert.Empty(Rows(none));
        Assert.Contains("Nicio comandă pentru filtrele alese.", none, StringComparison.Ordinal);

        // unul necunoscut e ca lipsă
        Assert.Equal(Rows(await PageAsync("/orders")), Rows(await PageAsync("/orders?method=nimeni-aici")));
    }

    [Fact]
    public async Task EachRowHasTheOrderAndALinkToItsLabels()
    {
        var number = (await NumbersAsync("2026-11-18"))[0];
        var order = (await database.RowsAsync("SELECT * FROM orders WHERE number = @number", new { number }))[0]!;
        var row = Row(await PageAsync("/orders"), number);

        Assert.Contains($"<td>{order["city"]}, {order["county"]}</td>", row, StringComparison.Ordinal);
        Assert.Contains($"<td>{Tms.Geo.Locations.Zones[order["zone"]!.GetValue<string>()]}</td>", row, StringComparison.Ordinal); // numele zonei, nu cheia
        Assert.Contains($"<td class=\"num\">{RomanianFormat.Number(order["volume_m3"]!.GetValue<double>(), 1)} m³</td>", row, StringComparison.Ordinal);
        Assert.Contains($"<td>{DateTime.Parse(order["received_at"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture):HH:mm}</td>", row, StringComparison.Ordinal);
        Assert.Contains($"href=\"/labels?parcel={number}-01\" title=\"Foi colete\" aria-label=\"Foi colete pentru {number}\"", row, StringComparison.Ordinal);

        // fără Etichete, fără link
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "shipping", "history"]);
        var withoutLabels = await PageAsync("/orders");
        Assert.DoesNotContain("labels?parcel=", withoutLabels, StringComparison.Ordinal);
        Assert.DoesNotContain("list-row-actions", withoutLabels, StringComparison.Ordinal);
        await new ModuleChoice(database.Database).SaveAsync(["inbound"]);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/orders")).StatusCode);
    }

    [Fact]
    public async Task ASearchHitOpensThePageWithTheOrder()
    {
        var number = (await NumbersAsync("2026-11-17"))[0];
        var hit = (await browser.JsonAsync(HttpMethod.Get, "/api/search?q=" + Uri.EscapeDataString(number))).Body!["groups"]![0]!["hits"]![0]!;

        Assert.Equal([number], Rows(await PageAsync("/" + hit["url"]!.GetValue<string>())));
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static List<string> Rows(string page) => [.. Regex.Matches(page, "<tr data-order=\"([^\"]+)\">").Select(m => m.Groups[1].Value)];

    private static string Row(string page, string number)
    {
        var start = page.IndexOf($"<tr data-order=\"{number}\">", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Lipsește comanda {number}");

        return page[start..page.IndexOf("</tr>", start, StringComparison.Ordinal)];
    }

    private async Task<(int Count, long Parcels, double Volume)> TotalsAsync(string day)
    {
        var row = (await database.RowsAsync("SELECT count(*)::int AS n, COALESCE(sum(parcels), 0)::bigint AS p, COALESCE(sum(volume_m3), 0)::float8 AS v FROM orders WHERE received_at::date = @day::date", new { day }))[0]!;

        return (row["n"]!.GetValue<int>(), row["p"]!.GetValue<long>(), row["v"]!.GetValue<double>());
    }

    private async Task<List<string>> NumbersAsync(string day, string where = "TRUE", string? like = null, string[]? numbers = null) =>
    [
        .. (await database.RowsAsync(
            $"SELECT number FROM orders WHERE received_at::date = @day::date AND ({where}) ORDER BY received_at DESC, id DESC",
            new { day, like = where.Contains("ILIKE", StringComparison.Ordinal) ? $"%{like}%" : like, numbers = numbers ?? [] }))
            .Select(r => r!["number"]!.GetValue<string>()),
    ];
}
