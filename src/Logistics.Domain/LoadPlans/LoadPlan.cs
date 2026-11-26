using System.Text.Json.Serialization;

namespace Logistics.Domain.LoadPlans;

/// <summary>
/// O simulare de încărcare: spațiul (copiat din <see cref="CargoSpaces"/> la început, cu măsurile
/// containerului sau ale remorcii primite, dacă sunt altele), marfa de încărcat și unde stă fiecare
/// bucată din ea. Ce nu are poziție a rămas afară. Regulile sunt în <see cref="LoadPlanRules"/>.
/// </summary>
/// <remarks>
/// Măsurile sunt în mm, întregi, iar greutățile în kg. Axele sunt cele din <c>Assets/app/packing.js</c>:
/// x de la peretele din față spre uși, y în sus, z pe lățime; o poziție e colțul bucății cel mai
/// apropiat de peretele din față, de podea și de peretele din stânga.
/// </remarks>
public sealed record LoadPlan
{
    public const int NameMaxLength = 120;

    /// <summary>Cele mai multe bucăți dintr-o simulare (toate cantitățile la un loc).</summary>
    public const int MaxUnits = 5_000;

    public int? Id { get; init; }

    public required string Name { get; init; }

    public required CargoSpace Space { get; init; }

    public IReadOnlyList<LoadGoods> Goods { get; init; } = [];

    public IReadOnlyList<Placement> Placements { get; init; } = [];

    public DateTimeOffset SavedAt { get; init; }

    public string SavedBy { get; init; } = "";

    public int Version { get; init; }

    /// <summary>Câte bucăți are toată marfa.</summary>
    [JsonIgnore]
    public int Units => Goods.Sum(goods => goods.Quantity);

    /// <summary>Greutatea mărfii puse (kg).</summary>
    [JsonIgnore]
    public decimal PlacedWeight => Placements.Sum(placement => Find(placement)?.Weight ?? 0);

    /// <summary>Cât din volumul interiorului ocupă marfa pusă (0–1).</summary>
    [JsonIgnore]
    public double PlacedVolumeRatio =>
        Placements.Sum(placement => Find(placement) is { } goods ? (double)goods.Length * goods.Width * goods.Height : 0)
        / ((double)Space.Length * Space.Width * Space.Height);

    private LoadGoods? Find(Placement placement) => Goods.FirstOrDefault(goods => goods.Id == placement.Goods);
}

/// <summary>Felul mărfii: un palet sau o cutie pusă direct pe podea.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GoodsKind>))]
public enum GoodsKind
{
    [JsonStringEnumMemberName("pallet")]
    Pallet,

    [JsonStringEnumMemberName("box")]
    Box,
}

/// <summary>
/// O marfă de încărcat: <see cref="Quantity"/> bucăți la fel, fiecare cu laturile ei (mm), greutatea
/// ei (kg) și dacă se poate pune peste alta și alta peste ea. <see cref="Id"/> e cheia ei în simulare
/// (o face pagina), după care o găsesc pozițiile. Un produs din fișe (<see cref="Product"/>, codul
/// lui) e paletul plin din fișă, cu măsurile de când a fost pus în simulare.
/// </summary>
public sealed record LoadGoods(string Id, GoodsKind Kind, string Name, int Length, int Width, int Height, decimal Weight, bool Stackable, int Quantity, string? Product = null)
{
    public const int IdMaxLength = 40;

    /// <summary>Cea mai mare latură a unei bucăți (mm).</summary>
    public const int MaxSide = 20_000;

    /// <summary>Cea mai mare greutate a unei bucăți (kg).</summary>
    public const decimal MaxWeight = 50_000;
}

/// <summary>Unde stă o bucată din marfa <see cref="Goods"/> (mm); <see cref="Turned"/>: rotită cu 90° pe podea.</summary>
public sealed record Placement(string Goods, int X, int Y, int Z, bool Turned = false);
