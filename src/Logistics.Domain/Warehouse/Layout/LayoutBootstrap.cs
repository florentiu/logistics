namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// O configurație de pornire, din locațiile de raft de acum: câte un raft pe rând (cu cele mai
/// multe coloane și niveluri din rând, iar celulele fără locație sărite), așezate perechi spate în
/// spate, cu culoare între perechi, cu coloana 01 spre calea principală, apoi recepția, expedierea
/// și rampele <see cref="DockNumbers"/>. Publicată neschimbată, nu adaugă și nu scoate nicio
/// locație; măsurile sunt cele obișnuite și se potrivesc apoi în editor.
/// </summary>
public static class LayoutBootstrap
{
    public const int BayWidth = 1800;

    public const int Depth = 1100;

    public const int LevelPitch = 1500;

    /// <summary>Între două rafturi spate în spate (mm).</summary>
    public const int Flue = 100;

    public const int Aisle = 3200;

    private const int Margin = 1000;

    private const int Highway = 4000;

    /// <summary>Rampele configurației de pornire, pe peretele de est.</summary>
    public static IReadOnlyList<int> DockNumbers { get; } = [1, 2, 3, 4];

    public static WarehouseLayout From(IReadOnlyList<Location> locations)
    {
        var rows = locations
            .Where(location => location.IsRack)
            .GroupBy(location => location.Row, StringComparer.Ordinal)
            .OrderBy(row => row.Key, StringComparer.Ordinal)
            .ToList();

        List<Rack> racks = [];
        var z = Margin + Aisle; // culoarul rândului dinspre nord
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var columns = row.Max(location => location.Column);
            var levels = row.Max(location => location.Level);
            var present = row.Select(location => (location.Column, location.Level)).ToHashSet();
            var facingNorth = i % 2 == 0; // perechi: primul cu fața spre nord, al doilea spre sud
            racks.Add(new Rack
            {
                Id = $"rack-{row.Key}",
                Row = row.Key,
                X = Margin + Aisle,
                Z = z,
                Rotation = facingNorth ? 0 : 180,
                // coloana 01 spre est, unde e calea principală
                Numbering = facingNorth ? Rack.Reverse : Rack.Forward,
                Depth = Depth,
                Height = (levels * LevelPitch) + 500,
                Bays = [.. Enumerable.Repeat(new Bay(BayWidth), columns)],
                Levels = [.. Enumerable.Range(0, levels).Select(level => new RackLevel(150 + (level * LevelPitch)))],
                Skip = [.. from column in Enumerable.Range(1, columns)
                           from level in Enumerable.Range(1, levels)
                           where !present.Contains((column, level))
                           select new Cell(column, level)],
            });
            z += Depth + (facingNorth ? Flue : Aisle);
        }

        var longest = racks.Count == 0 ? 10 * BayWidth : racks.Max(rack => rack.Length);
        var highwayX = Margin + Aisle + longest + 600;
        var areaX = highwayX + Highway + 600;
        // cât să încapă rândurile și rampele (câte 4,5 m de fiecare) pe peretele de est
        var width = Math.Max(Math.Max(20_000, (DockNumbers.Count + 1) * 4_500), racks.Count == 0 ? 0 : (racks[^1].Z + Depth + Aisle + Margin));
        var length = areaX + 8_000 + Margin;
        var height = Math.Max(8_000, (racks.Count == 0 ? 0 : racks.Max(rack => rack.Height)) + 1_500);
        var half = (width - (2 * Margin)) / 2;

        List<Zone> zones =
        [
            new() { Id = "highway", Kind = "highway", X = highwayX, Z = Margin, Length = Highway, Width = width - (2 * Margin) },
            new() { Id = "receiving", Kind = "receiving", Name = "RECEPȚIE", X = areaX, Z = Margin, Length = 8_000, Width = half - 500 },
            new() { Id = "dispatch", Kind = "dispatch", Name = "EXPEDIERE", X = areaX, Z = Margin + half + 500, Length = 8_000, Width = half - 500 },
        ];
        if (racks.Count > 0)
        {
            zones.Insert(0, new Zone
            {
                Id = "storage",
                Kind = "storage",
                Name = "ZONA RAFTURI",
                X = Margin,
                Z = Margin,
                Length = highwayX - Margin - 300,
                Width = width - (2 * Margin),
            });
        }

        // rampele, egal depărtate pe peretele de est
        var spacing = width / (DockNumbers.Count + 1);
        List<Dock> docksOnWall = [.. DockNumbers.Select((number, i) => new Dock
        {
            Id = $"dock-{number}",
            Number = number,
            Wall = "E",
            Offset = spacing * (i + 1),
            Width = Math.Min(3_500, spacing - 500),
        })];

        return new WarehouseLayout
        {
            Building = new Building(length, width, height),
            Racks = racks,
            Zones = zones,
            Docks = docksOnWall,
        };
    }
}
