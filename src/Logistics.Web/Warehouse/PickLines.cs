using Logistics.Domain.Warehouse;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Web.Warehouse;

/// <summary>Ordinea în care se culeg rândurile unei liste.</summary>
public static class PickLines
{
    /// <summary>
    /// Rândurile listei în ordinea culegerii, fiecare cu poziția lui din listă: a traseului ales în
    /// simulare (<see cref="Pick.Routed"/>), altfel a drumului prin culoare
    /// (<see cref="LayoutPlan.RouteIndex"/>; fără configurație, a codurilor raftului). Lipsurile la urmă.
    /// </summary>
    public static IReadOnlyList<(PickLine Line, int Index)> InOrder(Pick pick, LayoutPlan plan)
    {
        var lines = pick.Lines.Select((line, index) => (line, index)).OrderBy(entry => entry.line.Location is null ? 1 : 0);

        return pick.Routed
            ? [.. lines.ThenBy(entry => entry.index)]
            : [.. lines
                .ThenBy(entry => entry.line.Location is { } code ? plan.RouteIndex(code) : int.MaxValue)
                .ThenBy(entry => entry.line.Location, StringComparer.Ordinal)
                .ThenBy(entry => entry.index)];
    }
}
