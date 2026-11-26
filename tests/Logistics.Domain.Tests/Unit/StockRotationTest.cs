using Logistics.Domain.Settings;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Products;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Tests.Unit;

/// <summary>
/// Regulile de rotație a stocului, singure: în ce ordine pleacă loturile dintr-o locație și de pe
/// ce locații se ia întâi; cum se găsesc după cheie; regula din fișă, din CSV și din Setări.
/// </summary>
public sealed class StockRotationTest
{
    private static readonly LotFacts Old = Lot(2026, 11, 1, expires: new DateOnly(2027, 6, 30), batch: "L-VECHI");   // intrat primul, expiră târziu
    private static readonly LotFacts Soon = Lot(2026, 11, 10, expires: new DateOnly(2026, 12, 31), batch: "L-CURAND"); // expiră primul
    private static readonly LotFacts Fresh = Lot(2026, 11, 18, batch: "L-NOU");                                          // cel mai nou, fără dată

    [Theory]
    [InlineData("fefo", "L-CURAND L-VECHI L-NOU")] // întâi ce expiră; fără dată la urmă
    [InlineData("fifo", "L-VECHI L-CURAND L-NOU")] // întâi ce a intrat primul
    [InlineData("lifo", "L-NOU L-CURAND L-VECHI")] // întâi ce a intrat ultimul
    [InlineData("fewest-stops", "L-CURAND L-VECHI L-NOU")] // dintr-o locație, ca FEFO
    [InlineData("empty-first", "L-CURAND L-VECHI L-NOU")]
    [InlineData("at-hand", "L-CURAND L-VECHI L-NOU")]
    public void TheLotsOfALocationLeaveInTheOrderOfTheRule(string key, string order)
    {
        var rule = StockRotation.Find(key)!;

        Assert.Equal(order, string.Join(' ', rule.OrderLots([Fresh, Old, Soon], lot => lot).Select(lot => lot.Batch)));
    }

    [Fact]
    public void TheLocationsAreChosenByTheRule()
    {
        // A: puțin, cu lotul care expiră primul, sus; B: destul pentru tot, jos, departe; C: cel mai mult, jos, aproape
        StockSource[] sources =
        [
            new("A-01-3", 5, [Soon], RouteIndex: 1, Level: 3),
            new("B-04-1", 12, [Old], RouteIndex: 9, Level: 1),
            new("C-02-1", 30, [Fresh], RouteIndex: 4, Level: 1),
        ];
        string Order(RotationRule rule, decimal need) => string.Join(' ', rule.OrderSources(sources, need).Select(source => source.Location));

        Assert.Equal("A-01-3 B-04-1 C-02-1", Order(StockRotation.Fefo, 10));
        Assert.Equal("B-04-1 A-01-3 C-02-1", Order(StockRotation.Fifo, 10));
        Assert.Equal("C-02-1 A-01-3 B-04-1", Order(StockRotation.Lifo, 10));
        // cât mai puține opriri: întâi cele care au tot (dintre ele, după FEFO), altfel cele mai pline
        Assert.Equal("B-04-1 C-02-1 A-01-3", Order(StockRotation.FewestStops, 10));
        Assert.Equal("C-02-1 B-04-1 A-01-3", Order(StockRotation.FewestStops, 20));
        Assert.Equal("C-02-1 B-04-1 A-01-3", Order(StockRotation.FewestStops, 40));
        Assert.Equal("A-01-3 B-04-1 C-02-1", Order(StockRotation.EmptyFirst, 10)); // întâi cel cu mai puțin
        Assert.Equal("C-02-1 B-04-1 A-01-3", Order(StockRotation.AtHand, 10));     // jos întâi, apoi pe drum
        Assert.True(StockRotation.AtHand.UsesRoute);
        Assert.False(StockRotation.Fefo.UsesRoute);
    }

    [Fact]
    public void ARuleIsFoundByItsKey()
    {
        Assert.Same(StockRotation.Fifo, StockRotation.Find(" FIFO "));
        Assert.Null(StockRotation.Find("lilo"));
        Assert.Null(StockRotation.Find(""));
        Assert.Same(StockRotation.Fefo, StockRotation.Default);
        Assert.Equal("fefo, fifo, lifo, fewest-stops, empty-first, at-hand", StockRotation.Keys);
        Assert.All(StockRotation.All, rule => Assert.InRange(rule.Key.Length, 1, StockRotation.KeyMaxLength));
        Assert.Equal(StockRotation.All.Count, StockRotation.All.Select(rule => rule.Key).Distinct().Count());
    }

    [Fact]
    public void TheSheetTheCsvAndTheSettingsKnowTheRules()
    {
        var sheet = new ProductSheet("SKU-1", "Tricouri", "BUC", Rotation: "lifo");
        Assert.Same(StockRotation.Lifo, sheet.RotationRule);
        Assert.Empty(sheet.Problems());
        Assert.Equal(
            ["Regula de rotație „lilo” nu există (una dintre: fefo, fifo, lifo, fewest-stops, empty-first, at-hand)."],
            (sheet with { Rotation = "lilo" }).Problems());

        // în CSV: cheia (oricum scrisă), „implicit” (înapoi la Setări) sau nimic (rămâne ce era)
        var (rows, errors) = ProductCsv.Read("cod;rotatie\nSKU-1;FIFO\nSKU-2;implicit\nSKU-3;\n");
        Assert.Empty(errors);
        Assert.Equal(["fifo", "", null], rows.Select(row => row.Rotation));
        Assert.Equal(
            ["Rândul 2: „lilo” la rotatie nu e o regulă (fefo, fifo, lifo, fewest-stops, empty-first, at-hand sau implicit)."],
            ProductCsv.Read("cod;rotatie\nSKU-1;lilo\n").Errors);
        Assert.EndsWith(";buc_pe_palet;stivuibil;rotatie\r\nSKU-1;Tricouri;BUC;;;;;;;lifo\r\n", ProductCsv.Write([sheet]), StringComparison.Ordinal);

        // Setările: FEFO până se alege alta; o cheie necunoscută nu trece de validare
        Assert.Same(StockRotation.Fefo, CompanySettings.Defaults().Rotation);
        Assert.Same(StockRotation.Fifo, CompanySettings.From(new SettingsDocument { Rotation = "fifo" }).Rotation);
        Assert.Equal("fifo", CompanySettings.From(new SettingsDocument { Rotation = "fifo" }).ToDocument().Rotation);
        var invalid = new SettingsValidator().Validate(new SettingsDocument { Rotation = "lilo" });
        Assert.Contains(invalid.Errors, error => error.PropertyName == nameof(SettingsDocument.Rotation) && error.ErrorMessage == "Alege o regulă din listă.");
    }

    private static LotFacts Lot(int year, int month, int day, DateOnly? expires = null, string batch = "") =>
        new(expires, RomanianClock.At(new DateTime(year, month, day, 10, 0, 0)), batch);
}
