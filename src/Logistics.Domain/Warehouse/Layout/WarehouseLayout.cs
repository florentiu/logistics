using System.Text.Json;
using System.Text.Json.Serialization;

namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Configurația depozitului: hala, rafturile (rândurile de locații), zonele de pe podea, rampele,
/// echipamentele și clasele de marfă. Din ea se desenează depozitul (<c>Assets/three/warehouse</c>,
/// aceeași formă JSON) și din ea ies locațiile de raft (<see cref="LayoutLocations"/>).
/// </summary>
/// <remarks>
/// <para>
/// Măsurile sunt în milimetri, întregi. Hala are colțul de nord-vest în origine: x = lungimea (spre
/// est), z = lățimea (spre sud). Un raft e așezat de colțul conturului lui (x, z) și de rotație
/// (0, 90, 180, 270 de grade); fața lui (de unde se ia marfa) e spre nord la 0, spre vest la 90,
/// spre sud la 180 și spre est la 270.
/// </para>
/// <para>
/// Documentul se citește și se scrie cu <see cref="Shared.DocumentJson"/> (cheile camelCase).
/// Regulile lui sunt în <see cref="LayoutValidator"/>.
/// </para>
/// </remarks>
public sealed record WarehouseLayout
{
    /// <summary>Versiunea formei documentului (nu a configurației).</summary>
    public const int Schema = 1;

    /// <summary>Culoarul implicit din fața unui raft, dacă documentul nu spune altul (mm).</summary>
    public const int DefaultMinAisle = 2500;

    public int Version { get; init; } = Schema;

    public required Building Building { get; init; }

    /// <summary>Cât trebuie să rămână liber în fața fiecărui raft (mm): culoarul pentru stivuitor.</summary>
    public int? MinAisle { get; init; }

    public IReadOnlyList<Rack> Racks { get; init; } = [];

    public IReadOnlyList<Zone> Zones { get; init; } = [];

    public IReadOnlyList<Dock> Docks { get; init; } = [];

    public IReadOnlyList<Equipment> Equipment { get; init; } = [];

    public IReadOnlyList<StorageClass> StorageClasses { get; init; } = [];

    /// <summary>Culoarul cerut în fața rafturilor (mm).</summary>
    [JsonIgnore]
    public int Aisle => MinAisle ?? DefaultMinAisle;

    public StorageClass? Class(string? id) => id is null ? null : StorageClasses.FirstOrDefault(c => c.Id == id);

    /// <summary>Același document ca text JSON (pentru comparat ciorna cu versiunea publicată).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Shared.DocumentJson.Options);
}

/// <summary>Hala: lungimea (x), lățimea (z), înălțimea liberă și grila stâlpilor de pe pereții lungi (mm).</summary>
public sealed record Building(int Length, int Width, int Height, int? ColumnSpacing = null, int? PurlinSpacing = null)
{
    public const int DefaultColumnSpacing = 7700;

    /// <summary>Stâlpii stau la atât de pereți (mm), ca în desen.</summary>
    public const int ColumnInset = 200;

    /// <summary>Latura unui stâlp (mm).</summary>
    public const int ColumnSize = 320;

    [JsonIgnore]
    public Area Area => new(0, 0, Length, Width);

    /// <summary>
    /// Stâlpii halei: pe pereții de nord și de sud, egal depărtați pe lungime, la cel mult
    /// <see cref="ColumnSpacing"/>. Sunt obstacole: un raft nu poate sta peste ei.
    /// </summary>
    public IReadOnlyList<Area> Columns()
    {
        var spacing = Math.Max(1000, ColumnSpacing ?? DefaultColumnSpacing);
        var span = Length - (2 * ColumnInset);
        var count = (int)Math.Ceiling(span / (double)spacing) + 1;
        var half = ColumnSize / 2;
        List<Area> columns = [];
        for (var i = 0; i < count; i++)
        {
            var x = count == 1 ? Length / 2 : ColumnInset + (int)Math.Round(span * i / (double)(count - 1));
            foreach (var z in new[] { ColumnInset, Width - ColumnInset })
            {
                columns.Add(new Area(x - half, z - half, ColumnSize, ColumnSize));
            }
        }

        return columns;
    }
}

/// <summary>Un dreptunghi pe podeaua halei (mm): colțul de nord-vest, lungimea pe x, lățimea pe z.</summary>
public readonly record struct Area(int X, int Z, int Length, int Width)
{
    public int Right => X + Length;

    public int Bottom => Z + Width;

    /// <summary>Se suprapun (cele care doar se ating, nu)?</summary>
    public bool Overlaps(Area other) => X < other.Right && other.X < Right && Z < other.Bottom && other.Z < Bottom;

    public bool Within(Area outer) => X >= outer.X && Z >= outer.Z && Right <= outer.Right && Bottom <= outer.Bottom;
}

/// <summary>
/// Un raft: un rând de locații (<see cref="Row"/>), cu coloanele (<see cref="Bays"/>) și nivelurile
/// lui. Locația din coloana c și nivelul n e <c>{Row}-{c:00}-{n}</c> (<see cref="Location.Rack"/>),
/// în afară de celulele din <see cref="Skip"/> (deasupra unei uși, lângă un stâlp). Codurile sunt
/// aceleași la toate felurile (<see cref="Types"/>); felul schimbă desenul și ce înseamnă măsurile.
/// </summary>
public sealed record Rack
{
    /// <summary>Paletizare: grinzi, o locație pe coloană și nivel.</summary>
    public const string Pallet = "pallet";

    /// <summary>Polițe, pentru colete și marfă mică: nivelurile sunt polițele.</summary>
    public const string Shelf = "shelf";

    /// <summary>Stivuire la sol: locuri marcate pe podea; nivelurile sunt paleții unul peste altul, primul pe podea.</summary>
    public const string Floor = "floor";

    /// <summary>Consolă, pentru marfă lungă: stâlpi în spate, brațe spre culoar; nivelurile sunt brațele.</summary>
    public const string Cantilever = "cantilever";

    public const string Forward = "forward";

    public const string Reverse = "reverse";

    /// <summary>Felurile de raft, cu numele lor (ca <c>RACK_TYPES</c> din <c>Assets/three/warehouse/rack-types.js</c>).</summary>
    public static IReadOnlyDictionary<string, string> Types { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Pallet] = "Paletizare",
        [Shelf] = "Polițe",
        [Floor] = "Stivuire la sol",
        [Cantilever] = "Consolă",
    };

    public required string Id { get; init; }

    /// <summary>Codul rândului: 1–4 litere mari sau cifre.</summary>
    public required string Row { get; init; }

    /// <summary>Felul raftului (<see cref="Types"/>).</summary>
    public string Type { get; init; } = Pallet;

    /// <summary>Numele felului raftului („Polițe”).</summary>
    [JsonIgnore]
    public string TypeTitle => Types.GetValueOrDefault(Type, Types[Pallet]);

    public int X { get; init; }

    public int Z { get; init; }

    public int Rotation { get; init; }

    public int Depth { get; init; }

    /// <summary>Înălțimea stâlpilor (mm).</summary>
    public int Height { get; init; }

    public IReadOnlyList<Bay> Bays { get; init; } = [];

    /// <summary>Nivelurile, de jos în sus.</summary>
    public IReadOnlyList<RackLevel> Levels { get; init; } = [];

    /// <summary>Coloana 01 la începutul raftului (forward) sau la capăt (reverse); doar pentru desen.</summary>
    public string Numbering { get; init; } = Forward;

    /// <summary>Clasa de marfă a rândului (id din <see cref="WarehouseLayout.StorageClasses"/>); null = orice marfă.</summary>
    public string? StorageClass { get; init; }

    /// <summary>Sarcina pe o locație (kg), cât duce o coloană pe un nivel; null = nu se știe (nu se verifică greutatea).</summary>
    public int? MaxLoad { get; init; }

    /// <summary>Celulele fără locație.</summary>
    public IReadOnlyList<Cell> Skip { get; init; } = [];

    [JsonIgnore]
    public int Length => Bays.Sum(bay => bay.Width);

    /// <summary>Conturul pe hală.</summary>
    [JsonIgnore]
    public Area Footprint => Rotation % 180 == 0 ? new(X, Z, Length, Depth) : new(X, Z, Depth, Length);

    /// <summary>Spațiul din fața raftului, cât culoarul cerut: de acolo se ia marfa.</summary>
    public Area Front(int aisle)
    {
        var f = Footprint;
        return Rotation switch
        {
            0 => new(f.X, f.Z - aisle, f.Length, aisle),
            90 => new(f.X - aisle, f.Z, aisle, f.Width),
            180 => new(f.X, f.Bottom, f.Length, aisle),
            _ => new(f.Right, f.Z, aisle, f.Width),
        };
    }

    /// <summary>Clasa de marfă a unui nivel (1, 2 …): a lui, dacă are, altfel a rândului.</summary>
    public string? ClassOf(int level) => level >= 1 && level <= Levels.Count ? Levels[level - 1].StorageClass ?? StorageClass : StorageClass;

    /// <summary>Sarcina pe o locație de pe un nivel (kg): a nivelului, dacă are, altfel a rândului.</summary>
    public int? LoadOf(int level) => level >= 1 && level <= Levels.Count ? Levels[level - 1].MaxLoad ?? MaxLoad : MaxLoad;
}

/// <summary>O coloană a raftului: lățimea dintre axele stâlpilor (mm).</summary>
public sealed record Bay(int Width);

/// <summary>
/// Un nivel: înălțimea grinzii de la podea (mm) și, dacă sunt altele decât ale rândului, clasa de
/// marfă și sarcina pe o locație (kg).
/// </summary>
public sealed record RackLevel(int Elevation, string? StorageClass = null, int? MaxLoad = null);

/// <summary>O celulă a raftului: coloana și nivelul (de la 1).</summary>
public sealed record Cell(int Column, int Level);

/// <summary>O zonă marcată pe podea.</summary>
public sealed record Zone
{
    /// <summary>Felurile de zone și dacă un raft poate sta peste ele (zona rafturilor da, culoarele nu).</summary>
    public static IReadOnlyDictionary<string, bool> Kinds { get; } = new Dictionary<string, bool>(StringComparer.Ordinal)
    {
        ["receiving"] = false,
        ["dispatch"] = false,
        ["staging"] = false,
        ["charging"] = false,
        ["quarantine"] = false,
        ["aisle"] = false,
        ["highway"] = false,
        ["storage"] = true,
        ["custom"] = true,
    };

    public required string Id { get; init; }

    public required string Kind { get; init; }

    public string? Name { get; init; }

    public int X { get; init; }

    public int Z { get; init; }

    public int Length { get; init; }

    public int Width { get; init; }

    /// <summary>Unde e scris numele, dacă nu în mijloc.</summary>
    public FloorPoint? Label { get; init; }

    [JsonIgnore]
    public Area Area => new(X, Z, Length, Width);

    /// <summary>Rafturile nu au voie peste ea.</summary>
    [JsonIgnore]
    public bool KeepsRacksOut => Kinds.TryGetValue(Kind, out var allowed) && !allowed;
}

public sealed record FloorPoint(int X, int Z);

/// <summary>O rampă de încărcare, într-un perete: numărul ei (ca la Sosiri), peretele, unde e ușa și cât de lată e.</summary>
public sealed record Dock
{
    public static IReadOnlyList<string> Walls { get; } = ["N", "S", "E", "W"];

    public required string Id { get; init; }

    public int Number { get; init; }

    /// <summary>N, S, E sau W.</summary>
    public required string Wall { get; init; }

    /// <summary>Mijlocul ușii, de la capătul de vest (N, S) sau de nord (E, W) al peretelui (mm).</summary>
    public int Offset { get; init; }

    public int Width { get; init; }

    public string? Name { get; init; }

    public string? FloorLabel { get; init; }

    public int WallLength(Building building) => Wall is "N" or "S" ? building.Length : building.Width;
}

/// <summary>
/// Un echipament așezat pe hală (o bandă, o stație de încărcare): felul lui, locul și rotația.
/// Celelalte câmpuri (lungimea benzii, scannerul) sunt ale desenului și rămân cum au venit.
/// </summary>
public sealed record Equipment
{
    public required string Id { get; init; }

    public required string Kind { get; init; }

    public string? Name { get; init; }

    public int X { get; init; }

    public int Z { get; init; }

    public int Rotation { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Options { get; init; }
}

/// <summary>
/// O clasă de marfă (electronice, frig, chimicale): numele, culoarea din desen și ce produse îi
/// aparțin, după începutul codului (<see cref="Prefixes"/>) sau după cod (<see cref="Products"/>).
/// Pe un rând preferat (<see cref="Preferred"/>) marfa clasei merge întâi; pe unul exclusiv
/// (<see cref="Exclusive"/>) nu merge altă marfă.
/// </summary>
public sealed record StorageClass
{
    public const string Preferred = "preferred";

    public const string Exclusive = "exclusive";

    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>„#2563eb”.</summary>
    public required string Color { get; init; }

    public string Mode { get; init; } = Preferred;

    public IReadOnlyList<string> Prefixes { get; init; } = [];

    public IReadOnlyList<string> Products { get; init; } = [];

    [JsonIgnore]
    public bool IsExclusive => Mode == Exclusive;

    /// <summary>Produsul e al clasei (după cod sau după începutul codului, fără să conteze literele mari)?</summary>
    public bool Matches(string productCode) =>
        Products.Contains(productCode, StringComparer.OrdinalIgnoreCase)
        || Prefixes.Any(prefix => prefix.Length > 0 && productCode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
