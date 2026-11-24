namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Locațiile de raft ale unei configurații și ce se schimbă față de locațiile de acum, la publicare.
/// </summary>
public static class LayoutLocations
{
    /// <summary>
    /// Locațiile de raft, în ordinea rafturilor, apoi a coloanelor și a nivelurilor: fiecare
    /// coloană și fiecare nivel, în afară de celulele sărite. Aceleași coduri ca în desen
    /// (<c>locationCode</c> din <c>layout.js</c>).
    /// </summary>
    public static IReadOnlyList<Location> Of(WarehouseLayout layout)
    {
        List<Location> locations = [];
        foreach (var rack in layout.Racks)
        {
            var skip = rack.Skip.Select(cell => (cell.Column, cell.Level)).ToHashSet();
            for (var column = 1; column <= rack.Bays.Count; column++)
            {
                for (var level = 1; level <= rack.Levels.Count; level++)
                {
                    if (!skip.Contains((column, level)))
                    {
                        locations.Add(Location.Rack(rack.Row, column, level));
                    }
                }
            }
        }

        return locations;
    }

    /// <summary>Câte locații de raft are o configurație (fără să le facă).</summary>
    public static int Count(WarehouseLayout layout) =>
        layout.Racks.Sum(rack => (rack.Bays.Count * rack.Levels.Count) - rack.Skip.Distinct().Count(cell =>
            cell.Column >= 1 && cell.Column <= rack.Bays.Count && cell.Level >= 1 && cell.Level <= rack.Levels.Count));

    /// <summary>
    /// Ce se schimbă la locații dacă se publică configurația: locațiile noi, cele care rămân și cele
    /// scoase (rafturile care nu mai sunt în ea). Dintre cele scoase, cele cu marfă (stocul dat)
    /// opresc publicarea: marfa se mută întâi. Recepția și expedierea nu sunt rafturi: rămân.
    /// </summary>
    public static LayoutChange Change(WarehouseLayout layout, IReadOnlyList<Location> current, IReadOnlyList<StockItem> stock)
    {
        var wanted = Of(layout);
        var existing = current.Where(location => location.IsRack).ToDictionary(location => location.Code, StringComparer.Ordinal);
        var codes = wanted.Select(location => location.Code).ToHashSet(StringComparer.Ordinal);

        var added = wanted.Where(location => !existing.ContainsKey(location.Code)).ToList();
        var removed = existing.Values.Where(location => !codes.Contains(location.Code)).OrderBy(location => location.Code, StringComparer.Ordinal).ToList();
        var removedCodes = removed.Select(location => location.Code).ToHashSet(StringComparer.Ordinal);
        var inUse = stock
            .Where(item => removedCodes.Contains(item.Location))
            .GroupBy(item => item.Location, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new LocationInUse(group.Key, [.. group]))
            .ToList();

        return new LayoutChange(added, removed, inUse, wanted.Count - added.Count);
    }
}

/// <summary>Ce se schimbă la locații la publicare.</summary>
/// <param name="Added">Locațiile noi.</param>
/// <param name="Removed">Locațiile de raft care nu mai sunt în configurație.</param>
/// <param name="InUse">Dintre cele scoase, cele cu marfă: opresc publicarea.</param>
/// <param name="Kept">Câte rămân cum sunt (cu blocarea lor, dacă sunt blocate).</param>
public sealed record LayoutChange(IReadOnlyList<Location> Added, IReadOnlyList<Location> Removed, IReadOnlyList<LocationInUse> InUse, int Kept)
{
    public bool IsEmpty => Added.Count == 0 && Removed.Count == 0;
}

/// <summary>O locație care ar ieși din configurație, dar are marfă.</summary>
public sealed record LocationInUse(string Code, IReadOnlyList<StockItem> Stock);
