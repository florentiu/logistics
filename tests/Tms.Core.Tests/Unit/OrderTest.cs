using System.Text.Json.Nodes;
using Tms.Orders;
using Tms.Planning;
using Tms.Shared;
using Tms.Transport;

namespace Tms.Tests.Unit;

/// <summary>Comanda, coletele ei și destinațiile unei mutări.</summary>
public sealed class OrderTest
{
    [Fact]
    public void MoveTargetIsAMethodOrAVan()
    {
        var van = MoveTarget.Parse("vehicle:v1")!;
        var courier = MoveTarget.Parse("curier")!;

        Assert.Equal((Method.Flota, "v1", "vehicle:v1"), (van.Method, van.VehicleId, van.ToString()));
        Assert.Equal((Method.Curierat, (string?)null, "curier", "curier"), (courier.Method, courier.VehicleId, courier.CarrierId, courier.ToString()));
        foreach (var value in (string[])["", "vehicle:", "curierat", "Nume Cu Spații"])
        {
            Assert.Null(MoveTarget.Parse(value));
        }
    }

    [Fact]
    public void TotalsComeFromThePackages()
    {
        var order = Order.FromRow(Row(packages: """[{"l":60,"w":40,"h":40,"kg":7},{"l":120,"w":80,"h":150,"kg":200}]"""));

        Assert.Equal(2, order.Parcels);
        Assert.Equal(207.0, order.Kg);
        Assert.Equal(1.536, order.M3);
        Assert.True(order.HasPallet);
        Assert.Empty(order.Lines.EnumerateArray());
        Assert.Equal(45.6427, order.Point.Lat);
    }

    [Theory]
    [InlineData("2026-11-18 14:05:00", "14:05")]
    [InlineData("2026-11-17 14:05:00", "ieri 14:05")]
    [InlineData("2026-11-16 14:05:00", "16.11 14:05")]
    public void ReceivedLabelSaysTodayYesterdayOrTheDay(string receivedAt, string label)
    {
        var now = RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0));

        Assert.Equal(label, Order.FromRow(Row(receivedAt: receivedAt)).ReceivedLabel(now));
        Assert.Equal(label, Order.FromRow(Row(receivedAt: receivedAt)).ReceivedLabel(now.ToUniversalTime())); // oricare ar fi fusul primit
    }

    [Fact]
    public void ProductsAreTheLinesWithACodeAndTheLinesStayAsTheyCame()
    {
        const string lines = """
            [
                {"sku": "P-1", "name": "Încălțăminte sport", "qty": 160, "unit": "PR"},
                {"sku": "P-2", "qty": "2.5"},
                {"sku": "", "name": "Fără cod", "qty": 1},
                {"cn": "64041100", "name": "Linie veche", "qty": 3},
                {"sku": "P-3", "name": "Cantitate zero", "qty": 0}
            ]
            """;
        var order = Order.FromRow(Row(lines: lines));

        Assert.Equal([new OrderProduct("P-1", "Încălțăminte sport", 160), new OrderProduct("P-2", "P-2", 2.5)], order.Products());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(lines), order.ToJson(RomanianClock.At(new DateTime(2026, 11, 18, 17, 0, 0)))["lines"]));
    }

    private static Row Row(
        string receivedAt = "2026-11-18 14:05:00",
        string packages = """[{"l":60,"w":40,"h":40,"kg":7}]""",
        string? lines = null) => new(new Dictionary<string, object?>
        {
            ["number"] = "CMD-1",
            ["received_at"] = receivedAt,
            ["client"] = "Client SRL",
            ["city"] = "Brașov",
            ["county"] = "BV",
            ["zone"] = "transilvania",
            ["lat"] = "45.6427",
            ["lng"] = "25.5887",
            ["packages"] = packages,
            ["lines"] = lines,
        });
}
