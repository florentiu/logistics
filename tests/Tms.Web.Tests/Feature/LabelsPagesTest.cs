using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Tms.Settings;
using Tms.Tests.Support;
using Tms.Web.Modules;
using Tms.Web.Tests.Support;

namespace Tms.Web.Tests.Feature;

/// <summary>
/// Foile colete, prin HTTP, pe datele fixe (ceasul la 18.11.2026, 17:00; livrarea implicită e
/// mâine): pagina în care se aleg, foile unei comenzi, ale unei curse și ale unui colet, în A6
/// sau A4, previzualizarea din formular și cine apare pe foi. Din <c>AppSmokeTest.php</c> (foile),
/// <c>AuthTest.php</c> și <c>CompanyModulesTest.php</c>, plus teste noi pentru ce scrie pe foi.
/// </summary>
[Collection(DatabaseTests.Name)]
public sealed partial class LabelsPagesTest(TestDatabase database) : IAsyncLifetime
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
    public async Task TheLabelsPageIsDrawnByItsScript()
    {
        var page = await PageAsync("/labels");

        Assert.Contains("<title>Foi colete · TMS</title>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"labels-page\" data-module=\"labels\">", page, StringComparison.Ordinal);
        Assert.Contains("<iframe title=\"Previzualizarea foii coletului\" data-ref=\"frame\"></iframe>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOrderHasOneSheetPerParcel()
    {
        var (order, total) = await OrderAsync();

        var page = await PageAsync($"/labels/order/{order}");
        Assert.Contains($"<title>Etichete {order} · TMS</title>", page, StringComparison.Ordinal);
        Assert.Contains($"<h1>Comanda {order}</h1>", page, StringComparison.Ordinal);
        Assert.Contains($"{total} {(total == 1 ? "colet" : "colete")} · livrare 19.11.2026", page, StringComparison.Ordinal); // mâine
        Assert.Equal(total, Labels(page));
        Assert.Equal(total, Regex.Count(page, "<section class=\"sheet a6\">")); // o foaie pe pagină
        Assert.Contains($"<div class=\"code\">{order}-01</div>", page, StringComparison.Ordinal);
        Assert.Contains($"<strong>1 / {total}</strong>", page, StringComparison.Ordinal);
        Assert.Contains($"<div class=\"qr\" title=\"http://localhost/labels/parcel/{order}/1\"><svg", page, StringComparison.Ordinal); // codul QR duce la colet
        Assert.Contains($"<a href=\"/labels/order/{order}?date=2026-11-19&amp;format=a6\" class=\"active\">A6 · o foaie pe pagină</a>", page, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/labels/order/{order}?date=2026-11-19&amp;format=a4\" class=\"\">A4 · 4 pe pagină</a>", page, StringComparison.Ordinal);
        Assert.Contains("<body class=\"\">", page, StringComparison.Ordinal);
        Assert.Contains("@page { size: 105mm 148mm; margin: 0; }", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Toate coletele comenzii", page, StringComparison.Ordinal);

        // A4: câte patru pe pagină
        var a4 = await PageAsync($"/labels/order/{order}?format=a4&date=2026-11-20");
        Assert.Equal((total + 3) / 4, Regex.Count(a4, "<section class=\"sheet a4\">"));
        Assert.Equal(total, Labels(a4));
        Assert.Contains("@page { size: 210mm 297mm; margin: 0; }", a4, StringComparison.Ordinal);
        Assert.Contains("class=\"active\">A4 · 4 pe pagină</a>", a4, StringComparison.Ordinal);
        Assert.Contains("· livrare 20.11.2026", a4, StringComparison.Ordinal);
        Assert.Contains($"href=\"/labels/order/{order}?date=2026-11-20&amp;format=a6\"", a4, StringComparison.Ordinal); // ziua rămâne

        // în aplicație, doar foile
        var embed = await PageAsync($"/labels/order/{order}?embed=1");
        Assert.Contains("<body class=\"embed\">", embed, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"toolbar\"", embed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneParcelLinksToAllTheSheetsOfItsOrder()
    {
        var (order, _) = await OrderAsync();

        var page = await PageAsync($"/labels/parcel/{order}/1");
        Assert.Contains($"<title>Colet {order}-01 · TMS</title>", page, StringComparison.Ordinal);
        Assert.Equal(1, Labels(page));
        Assert.Contains("1 colet · livrare", page, StringComparison.Ordinal);
        Assert.Contains($"<a href=\"/labels/order/{order}\">Toate coletele comenzii</a>", page, StringComparison.Ordinal);

        // ce nu există: pagina 404, cu mesajul ei
        foreach (var (path, message) in new[]
        {
            ($"/labels/parcel/{order}/99", $"Coletul 99 al comenzii {order} nu există."),
            ($"/labels/parcel/{order}/0", $"Coletul 0 al comenzii {order} nu există."),
            ("/labels/order/CMD-99999", "Comanda CMD-99999 nu există."),
            ("/labels/trip/v999", "Duba nu are cursă în planul de azi."),
        })
        {
            var missing = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Contains($"<p class=\"text-body-secondary mb-4\">{message}</p>", await missing.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/labels/parcel/{order}/unu")).StatusCode);

        // o comandă fără colete n-are foi
        await database.ExecuteAsync("UPDATE orders SET packages = '[]' WHERE number = @order", new { order });
        var empty = await browser.GetAsync($"/labels/order/{order}");
        Assert.Equal(HttpStatusCode.NotFound, empty.StatusCode);
        Assert.Contains($"Comanda {order} nu există.", await empty.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATripHasItsSheetsInTheOrderOfTheStops()
    {
        var plan = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!;
        var trip = plan["vehicles"]!.AsArray().First(v => v!["orders"]!.AsArray().Count > 0)!;
        var (id, plate, destination) = (trip["id"]!.GetValue<string>(), trip["plate"]!.GetValue<string>(), trip["destination"]!.GetValue<string>());
        var stops = trip["orders"]!.AsArray().Select(o => o!["id"]!.GetValue<string>()).ToList();

        var page = await PageAsync($"/labels/trip/{id}");
        Assert.Contains($"<title>Etichete {plate} · TMS</title>", page, StringComparison.Ordinal);
        Assert.Contains($"<h1>Cursa {plate} → {destination}</h1>", page, StringComparison.Ordinal);
        var orders = Regex.Matches(page, "<div class=\"caption\">Comanda</div>\\s*<div>([^< ]+)").Select(m => m.Groups[1].Value).Distinct();
        Assert.Equal(stops, orders); // în ordinea opririlor

        var first = Label(page, 0);
        Assert.Contains("<div class=\"stop\"><div><span>Oprirea</span><br><strong>1</strong></div></div>", first, StringComparison.Ordinal);
        Assert.Contains($"<div class=\"muted\">Cursa → {destination} · oprirea 1 din {stops.Count}</div>", first, StringComparison.Ordinal);
        Assert.Contains($"<div class=\"what\">Mașina proprie · {plate}</div>", first, StringComparison.Ordinal);
        Assert.Matches("UIT e-Transport</span><span class=\"field\"></span>|UIT e-Transport: nu e necesar \\(sub prag\\)", first);

        // fără oprire (corectată la „0”, ca nimic în PHP), nici căsuța ei
        var noStop = await browser.JsonAsync(HttpMethod.Post, $"/labels/parcel/{stops[0]}/1/preview", new JsonObject { ["fields"] = new JsonObject { ["transport.stop"] = "0" } });
        Assert.Equal(HttpStatusCode.OK, noStop.Status);
        Assert.Contains("Mașina proprie", noStop.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"stop\"", noStop.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("UIT", Label(noStop.Text, 0), StringComparison.Ordinal);

        // A4: câte patru foi pe o pagină, ultima cu ce rămâne
        var labels = Labels(page);
        Assert.True(labels > 4, "o cursă cu mai mult de patru colete");
        var a4 = (await PageAsync($"/labels/trip/{id}?format=a4")).Split("<section class=\"sheet a4\">").Skip(1).Select(Labels).ToList();
        Assert.Equal([.. Enumerable.Repeat(4, labels / 4), .. labels % 4 > 0 ? new[] { labels % 4 } : []], a4);
    }

    [Fact]
    public async Task CourierParcelsHaveAPlaceForTheAwb()
    {
        var plan = (await browser.JsonAsync(HttpMethod.Get, "/api/plan")).Body!;
        var courier = plan["orders"]!.AsArray().First(o => o!["method"]!.GetValue<string>() == "curier")!["id"]!.GetValue<string>();

        var sheet = Label(await PageAsync($"/labels/parcel/{courier}/1"), 0);
        Assert.Contains("<div class=\"write\"><span class=\"caption\">AWB</span><span class=\"field\"></span></div>", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"stop\"", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("UIT", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePreviewShowsTheFormWithoutSavingIt()
    {
        var (order, _) = await OrderAsync();

        var preview = await browser.JsonAsync(HttpMethod.Post, $"/labels/parcel/{order}/1/preview", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil", ["content.kg"] = "9.5" } });
        Assert.Equal(HttpStatusCode.OK, preview.Status);
        Assert.Contains("<body class=\"embed\">", preview.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"toolbar\"", preview.Text, StringComparison.Ordinal);
        Assert.Contains("<div class=\"notes\">Fragil</div>", preview.Text, StringComparison.Ordinal);
        Assert.Contains(" · 9,5 kg</div>", preview.Text, StringComparison.Ordinal); // cu virgulă
        Assert.DoesNotContain("Fragil", await PageAsync($"/labels/parcel/{order}/1"), StringComparison.Ordinal); // nu s-a salvat

        Assert.Equal(HttpStatusCode.NotFound, (await browser.JsonAsync(HttpMethod.Post, $"/labels/parcel/{order}/99/preview", new JsonObject())).Status);

        // „0” e ca nimic, ca în PHP: nici strada, nici CUI-ul destinatarului
        var zero = await browser.JsonAsync(HttpMethod.Post, $"/labels/parcel/{order}/1/preview", new JsonObject { ["fields"] = new JsonObject { ["recipient.street"] = "0", ["recipient.cui"] = "0" } });
        var recipient = Between(zero.Text, "<div class=\"box recipient\">", "<div class=\"middle\">");
        Assert.DoesNotContain("<div>0</div>", recipient, StringComparison.Ordinal);
        Assert.DoesNotContain("CUI", recipient, StringComparison.Ordinal);

        // o corectură salvată apare pe foaie
        await browser.JsonAsync(HttpMethod.Put, $"/api/parcels/{order}/1", new JsonObject { ["fields"] = new JsonObject { ["notes"] = "Fragil" } });
        Assert.Contains("<div class=\"notes\">Fragil</div>", await PageAsync($"/labels/parcel/{order}/1"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSenderComesFromTheSettings()
    {
        var (order, _) = await OrderAsync();
        await CompanyAsync(new Company());
        var blank = Label(await PageAsync($"/labels/parcel/{order}/1"), 0);
        Assert.Contains("<div class=\"brand\"><strong></strong></div>", blank, StringComparison.Ordinal);
        Assert.DoesNotContain("· CUI", blank, StringComparison.Ordinal);

        await CompanyAsync(new Company(Name: "Țesături Âna SRL", Cui: "12345678", Street: "Str. Principală 1"));
        var sheet = Label(await PageAsync($"/labels/parcel/{order}/1"), 0);
        Assert.Contains("<div class=\"brand\"><strong>ȚESĂTURI ÂNA SRL</strong></div>", sheet, StringComparison.Ordinal);
        Assert.Matches("<strong>Expeditor:</strong> Țesături Âna SRL\\s*· Str\\. Principală 1, [^,<]+, jud\\. [^<]+\\s*· CUI 12345678\\s*</div>", sheet);
    }

    [Fact]
    public async Task TheSheetsUseTheStandardTheme()
    {
        var (order, _) = await OrderAsync();
        var page = await PageAsync($"/labels/order/{order}");
        var tokens = await File.ReadAllTextAsync(Path.Combine(Repository.Root, "src", "Tms.Web", "Assets", "styles", "_tokens.scss"));

        // aceleași valori ca interfața (pagina de tipărit n-o încarcă)
        foreach (Match token in TokenPattern().Matches(Between(page, "/* tema standard", "}")))
        {
            Assert.Contains($"{token.Groups[1].Value}: {token.Groups[2].Value};", tokens, StringComparison.Ordinal);
        }
        Assert.Equal(10, TokenPattern().Count(Between(page, "/* tema standard", "}")));
    }

    [Fact]
    public async Task WithoutTheModuleOrALoginThereAreNoSheets()
    {
        using (var guest = app.Browser())
        {
            Assert.Equal("/login?ReturnUrl=%2Flabels%2Ftrip%2Fv1", (await guest.GetAsync("/labels/trip/v1")).RedirectsTo);
        }

        var (order, _) = await OrderAsync();
        await new ModuleChoice(database.Database).SaveAsync(["inbound", "warehouse", "orders", "planning", "fleet", "shipping", "loading", "history"]);
        foreach (var path in new[] { "/labels", $"/labels/order/{order}", $"/labels/parcel/{order}/1" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        }
    }

    private async Task<(string Order, int Total)> OrderAsync()
    {
        var order = (await browser.JsonAsync(HttpMethod.Get, "/api/parcels")).Body!["groups"]![0]!["orders"]![0]!["id"]!.GetValue<string>();

        return (order, (await browser.JsonAsync(HttpMethod.Get, $"/api/parcels/{order}/1")).Body!["total"]!.GetValue<int>());
    }

    private async Task CompanyAsync(Company company)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<SettingsStore>();
        await store.SaveAsync((await store.LoadAsync()) with { Company = company });
    }

    private async Task<string> PageAsync(string path)
    {
        var page = await browser.GetAsync(path);
        Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");

        return await page.Content.ReadAsStringAsync();
    }

    private static int Labels(string page) => Regex.Count(page, "<article class=\"label\">");

    private static string Label(string page, int index) => page.Split("<article class=\"label\">")[index + 1].Split("</article>")[0];

    private static string Between(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Lipsește {from}");

        return text[start..text.IndexOf(to, start, StringComparison.Ordinal)];
    }

    [GeneratedRegex("(--tms-[a-z0-9-]+): ([^;]+);")]
    private static partial Regex TokenPattern();
}
