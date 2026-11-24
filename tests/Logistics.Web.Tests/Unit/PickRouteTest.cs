using System.Text.Json;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Tests.Support;
using Logistics.Web.Warehouse;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Pagina Culegere: rândurile unei liste vin în ordinea drumului prin culoare (configurația demo),
/// lipsurile la urmă, fiecare cu poziția lui din listă, după care se trimite cât s-a cules.
/// </summary>
public sealed class PickRouteTest
{
    [Fact]
    public async Task TheLinesOfAPickListFollowTheRouteAndKeepTheirPositions()
    {
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Repository.Root, "tests", "Support", "fixtures", "warehouse-layout.json")));
        var plan = LayoutPlan.Of(DocumentJson.Read<WarehouseLayout>(fixture.RootElement.GetProperty("layout")));
        var pick = Pick.Prepare("CMD-1", "Client", [
            new PickLine("SKU-1", "Unu", "BUC", 1, "C-06-1"),
            new PickLine("SKU-2", "Doi", "BUC", 1, null),
            new PickLine("SKU-3", "Trei", "BUC", 1, "A-01-1"),
            new PickLine("SKU-4", "Patru", "BUC", 1, "B-06-1"),
        ], RomanianClock.At(new DateTime(2026, 11, 24, 9, 0, 0)));
        var page = new PickingPage([], [pick], [], [], plan);

        Assert.Equal([("B-06-1", 3), ("A-01-1", 2), ("C-06-1", 0), (null, 1)], page.Route(pick).Select(entry => (entry.Line.Location, entry.Index)));
        using var lines = JsonDocument.Parse(page.LinesJson(pick));
        Assert.Equal([3, 2, 0, 1], lines.RootElement.EnumerateArray().Select(line => line.GetProperty("index").GetInt32()));

        // fără configurație: după codul raftului
        Assert.Equal(["A-01-1", "B-06-1", "C-06-1", null], new PickingPage([], [pick], [], [], LayoutPlan.Empty).Route(pick).Select(entry => entry.Line.Location));
    }
}
