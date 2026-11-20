using Tms.Fleet;
using Tms.Shared;

namespace Tms.Tests.Unit;

/// <summary>Rândurile din bază se citesc la fel oricum ar veni numerele: întregi, text sau cu zecimale.</summary>
public sealed class RowTest
{
    [Fact]
    public void AVehicleIsReadFromItsRow()
    {
        var row = new Row(new Dictionary<string, object?>
        {
            ["id"] = "v1",
            ["plate"] = "B 01 TMS",
            ["type"] = "Dubă",
            ["cargo_l"] = 430L,     // bigint
            ["cargo_w"] = "175",    // text
            ["cargo_h"] = 190.6m,   // numeric: se taie la întreg
            ["driver"] = DBNull.Value,
        });

        Assert.Equal(new Vehicle("v1", "B 01 TMS", "Dubă", 430, 175, 190), Vehicle.FromRow(row));
        Assert.Equal(14.2975, Vehicle.FromRow(row).CapacityM3, 6);
    }

    [Fact]
    public void AMissingColumnIsAnErrorButAnEmptyOneIsNull()
    {
        var row = new Row(new Dictionary<string, object?> { ["driver"] = null, ["sort"] = 1 });

        Assert.Null(row.GetStringOrNull("driver"));
        Assert.Equal("1", row.GetString("sort"));
        Assert.False(row.Has("plate"));
        Assert.Throws<KeyNotFoundException>(() => row.GetString("plate"));
    }
}
