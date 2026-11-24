namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Ce știe depozitul din configurația publicată, pentru lucrul de zi cu zi: unde e fiecare locație
/// pe hală, ce clasă de marfă are (a nivelului, altfel a rândului), de unde se ia marfa din ea
/// (punctul din culoar, în fața ei), cât de departe e de recepție și în ce ordine se trece pe la
/// locații pe drumul prin culoare. Fără configurație publicată (<see cref="Empty"/>) nu știe nimic:
/// orice locație primește orice marfă, iar ordinea e cea a codurilor.
/// </summary>
/// <remarks>
/// Geometria e aceeași ca în desen (<c>rackSlots</c> din <c>Assets/three/warehouse/layout.js</c>):
/// raftul are coloanele de-a lungul lui, fața spre -z în sistemul lui, și e rotit în jurul mijlocului.
/// </remarks>
public sealed class LayoutPlan
{
    /// <summary>Două puncte din culoar mai apropiate de atât (pe lățimea culoarului) sunt în același culoar (mm).</summary>
    private const int SameAisle = 1500;

    private readonly IReadOnlyDictionary<string, Slot> slots;
    private readonly IReadOnlyList<StorageClass> classes;
    private readonly (double X, double Z)? receiving;
    private readonly Dictionary<string, int> route;

    private LayoutPlan(IReadOnlyDictionary<string, Slot> slots, IReadOnlyList<StorageClass> classes, (double X, double Z)? receiving)
    {
        this.slots = slots;
        this.classes = classes;
        this.receiving = receiving;
        route = Route(slots.Values);
    }

    public static LayoutPlan Empty { get; } = new(new Dictionary<string, Slot>(), [], null);

    /// <summary>Planul unei configurații (null: <see cref="Empty"/>).</summary>
    public static LayoutPlan Of(WarehouseLayout? layout)
    {
        if (layout is null)
        {
            return Empty;
        }
        var aisle = layout.Aisle;
        var slots = new Dictionary<string, Slot>(StringComparer.Ordinal);
        foreach (var rack in layout.Racks)
        {
            var skip = rack.Skip.Select(cell => (cell.Column, cell.Level)).ToHashSet();
            var columns = Columns(rack);
            var footprint = rack.Footprint;
            var cx = footprint.X + (footprint.Length / 2.0);
            var cz = footprint.Z + (footprint.Width / 2.0);
            var (cos, sin) = Turn(rack.Rotation);
            var along = rack.Rotation % 180 == 0;
            // lățimea coloanelor, în ordinea numerotării (ca Columns)
            var widths = rack.Bays.Select(bay => bay.Width).ToList();
            if (rack.Numbering == Rack.Reverse)
            {
                widths.Reverse();
            }
            for (var c = 0; c < columns.Count; c++)
            {
                for (var l = 0; l < rack.Levels.Count; l++)
                {
                    if (skip.Contains((c + 1, l + 1)))
                    {
                        continue;
                    }
                    var lx = columns[c];
                    var front = -(rack.Depth / 2.0) - (aisle / 2.0); // în culoar, la jumătatea lui
                    var code = Location.Rack(rack.Row, c + 1, l + 1).Code;
                    slots[code] = new Slot(
                        code,
                        rack.Row,
                        c + 1,
                        l + 1,
                        rack.ClassOf(l + 1),
                        cx + (lx * cos),
                        cz - (lx * sin),
                        cx + (lx * cos) + (front * sin),
                        cz - (lx * sin) + (front * cos),
                        along,
                        new LocationSpace(rack.Type, widths[c], rack.Depth, Clearance(rack, l), rack.LoadOf(l + 1)));
                }
            }
        }

        // recepția: mijlocul primei zone de recepție, altfel prima rampă (la perete)
        (double X, double Z)? receiving = layout.Zones.FirstOrDefault(zone => zone.Kind == "receiving") is { } zone
            ? (zone.X + (zone.Length / 2.0), zone.Z + (zone.Width / 2.0))
            : layout.Docks.Count > 0 ? DockPoint(layout.Docks[0], layout.Building) : null;

        return new LayoutPlan(slots, layout.StorageClasses, receiving);
    }

    /// <summary>E pe plan?</summary>
    public bool Knows(string code) => slots.ContainsKey(code);

    /// <summary>Clasa de marfă a unui produs: prima clasă (în ordinea din configurație) care îl cuprinde.</summary>
    public StorageClass? ClassOf(string productCode) => classes.FirstOrDefault(c => c.Matches(productCode));

    /// <summary>Clasa locației (a nivelului, altfel a rândului); null: orice marfă.</summary>
    public StorageClass? ClassAt(string location) =>
        slots.TryGetValue(location, out var slot) && slot.StorageClass is { } id ? classes.FirstOrDefault(c => c.Id == id) : null;

    /// <summary>Felul raftului locației (<see cref="Rack.Types"/>); al paletizării, dacă nu e pe plan.</summary>
    public string TypeAt(string location) => slots.TryGetValue(location, out var slot) ? slot.Space.Type : Rack.Pallet;

    /// <summary>Spațiul locației (pentru capacitate); null dacă nu e pe plan.</summary>
    public LocationSpace? SpaceAt(string location) => slots.TryGetValue(location, out var slot) ? slot.Space : null;

    /// <summary>
    /// Locația primește produsul? Nu, doar dacă e pe un rând exclusiv al altei clase (sau al unei
    /// clase de care produsul nu ține).
    /// </summary>
    public bool Accepts(string location, string productCode) =>
        ClassAt(location) is not { IsExclusive: true } only || only.Matches(productCode);

    /// <summary>
    /// Cât de potrivită e o locație liberă pentru un produs, cea mai bună întâi: întâi rândurile
    /// clasei lui, apoi cele fără clasă, apoi cele preferate de altă clasă; apoi cea mai aproape de
    /// recepție (pe drumul prin culoare), apoi cea mai joasă. Locațiile care nu sunt pe plan vin la urmă.
    /// </summary>
    public (int Fit, double Distance, int Level) Rank(string location, string productCode)
    {
        if (!slots.TryGetValue(location, out var slot))
        {
            return (3, 0, 0);
        }
        var own = ClassOf(productCode);
        var here = ClassAt(location);
        var fit = here is null ? 1 : own is not null && here.Id == own.Id ? 0 : 2;

        return (fit, receiving is { } r ? Math.Abs(slot.PickX - r.X) + Math.Abs(slot.PickZ - r.Z) : 0, slot.Level);
    }

    /// <summary>
    /// Locul pe drumul de culegere (mai mic = mai devreme): culoar după culoar, de la nord la sud și
    /// de la vest la est, fiecare parcurs în sensul invers celui dinainte (drumul în S), iar într-un
    /// loc, de jos în sus. Locațiile care nu sunt pe plan vin la urmă, după cod.
    /// </summary>
    public int RouteIndex(string location) => route.TryGetValue(location, out var index) ? index : int.MaxValue;

    /// <summary>Codurile, în ordinea drumului de culegere.</summary>
    public IReadOnlyList<string> InRoute(IEnumerable<string> codes) =>
        [.. codes.OrderBy(RouteIndex).ThenBy(code => code, StringComparer.Ordinal)];

    /// <summary>Mijloacele coloanelor (mm, în sistemul raftului), în ordinea numerotării.</summary>
    private static List<double> Columns(Rack rack)
    {
        var start = -rack.Length / 2.0;
        var centers = new List<double>();
        foreach (var bay in rack.Bays)
        {
            centers.Add(start + (bay.Width / 2.0));
            start += bay.Width;
        }
        if (rack.Numbering == Rack.Reverse)
        {
            centers.Reverse();
        }

        return centers;
    }

    /// <summary>
    /// Înălțimea liberă a unui nivel (mm, de la 0): până la nivelul de deasupra; la ultimul, cât cel
    /// de dedesubt, dacă stâlpii îl lasă (ca rackSlots din Assets/three/warehouse/layout.js).
    /// </summary>
    private static int Clearance(Rack rack, int level)
    {
        var elevation = rack.Levels[level].Elevation;
        var clearance = level + 1 < rack.Levels.Count
            ? rack.Levels[level + 1].Elevation - elevation
            : Math.Min(rack.Height - elevation, level > 0 ? elevation - rack.Levels[level - 1].Elevation : int.MaxValue);

        return Math.Max(200, clearance);
    }

    /// <summary>cos și sin ale rotației, exacte pentru unghiurile drepte.</summary>
    private static (double Cos, double Sin) Turn(int rotation) => (((rotation % 360) + 360) % 360) switch
    {
        0 => (1, 0),
        90 => (0, 1),
        180 => (-1, 0),
        270 => (0, -1),
        var other => (Math.Cos(other * Math.PI / 180), Math.Sin(other * Math.PI / 180)),
    };

    private static (double X, double Z) DockPoint(Dock dock, Building building) => dock.Wall switch
    {
        "N" => (dock.Offset, 0),
        "S" => (dock.Offset, building.Width),
        "W" => (0, dock.Offset),
        _ => (building.Length, dock.Offset),
    };

    /// <summary>
    /// Drumul în S: punctele din culoar, grupate pe culoare (rafturile de-a lungul halei au culoarul
    /// pe z, cele de-a latul ei pe x), culoarele în ordine, fiecare parcurs alternativ.
    /// </summary>
    private static Dictionary<string, int> Route(IEnumerable<Slot> all)
    {
        var order = new List<Slot>();
        foreach (var group in all.GroupBy(slot => slot.Along).OrderByDescending(group => group.Key))
        {
            // culoarul: coordonata punctului din culoar, pe lățimea lui (z sau x), adunată în grupuri apropiate
            var across = (Slot slot) => group.Key ? slot.PickZ : slot.PickX;
            var along = (Slot slot) => group.Key ? slot.PickX : slot.PickZ;
            var aisles = new List<List<Slot>>();
            foreach (var slot in group.OrderBy(across))
            {
                if (aisles.Count == 0 || across(slot) - across(aisles[^1][0]) > SameAisle)
                {
                    aisles.Add([]);
                }
                aisles[^1].Add(slot);
            }
            for (var i = 0; i < aisles.Count; i++)
            {
                var forward = i % 2 == 0;
                order.AddRange(aisles[i]
                    .OrderBy(slot => forward ? along(slot) : -along(slot))
                    .ThenBy(slot => slot.Level)
                    .ThenBy(slot => slot.Code, StringComparer.Ordinal));
            }
        }

        return order.Select((slot, index) => (slot.Code, index)).ToDictionary(pair => pair.Code, pair => pair.index, StringComparer.Ordinal);
    }

    /// <summary>O locație pe hală: mijlocul ei (X, Z) și punctul din culoar de unde se ia marfa (PickX, PickZ), în mm.</summary>
    private sealed record Slot(string Code, string Row, int Column, int Level, string? StorageClass, double X, double Z, double PickX, double PickZ, bool Along, LocationSpace Space);
}
