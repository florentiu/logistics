namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Spațiul unei locații de raft, din configurația publicată: felul raftului, lățimea coloanei,
/// adâncimea și înălțimea liberă (până la nivelul de deasupra; la ultimul, cât cel de dedesubt,
/// dacă stâlpii îl lasă), în mm, și sarcina pe locație (kg), dacă e dată. Din ele: câți paleți
/// încap și volumul folosibil.
/// </summary>
public sealed record LocationSpace(string Type, int Width, int Depth, int Clearance, int? MaxLoad)
{
    /// <summary>Un palet EUR (0,8 m lățime) cu loc de manevră, pe lățimea coloanei (mm): 1,8 m iau doi.</summary>
    public const int PalletPitch = 900;

    /// <summary>Un palet pe adâncimea unui loc de la sol (mm): 2,4 m iau doi, unul în spatele altuia.</summary>
    public const int PalletDepth = 1_200;

    /// <summary>Cât din cutia locației se poate umple (loc de manevră, goluri între colete).</summary>
    public const double Usable = 0.85;

    /// <summary>
    /// Câți paleți încap: la paletizare, pe lățimea coloanei; la sol, pe adâncimea locului; la polițe
    /// și la consolă nu se pun paleți (null).
    /// </summary>
    public int? Pallets => Type switch
    {
        Rack.Shelf or Rack.Cantilever => null,
        Rack.Floor => Math.Max(1, (Depth + 50) / PalletDepth),
        _ => Math.Max(1, Width / PalletPitch),
    };

    /// <summary>Volumul folosibil (m³): lățimea × adâncimea × înălțimea liberă, cât <see cref="Usable"/> din el.</summary>
    public double Volume => Width / 1000d * (Depth / 1000d) * (Clearance / 1000d) * Usable;
}
