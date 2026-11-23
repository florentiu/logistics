using Logistics.Domain.Fleet;
using Logistics.Domain.Settings.Transport;

namespace Logistics.Domain.Loading;

/// <summary>
/// O încărcătură din planul confirmat al unei zile: cursa unei mașini din flotă sau tot ce
/// pleacă printr-un transportator. Comenzile mașinii sunt în ordinea încărcării: ultima
/// oprire intră prima în mașină, ca prima livrare să fie la ușă.
/// </summary>
/// <param name="PlanDate">Ziua planului.</param>
/// <param name="Key">„flota:V2” pentru o mașină, cheia transportatorului altfel.</param>
/// <param name="Title">Numărul mașinii sau numele transportatorului.</param>
/// <param name="Vehicle">Mașina, la flotă.</param>
/// <param name="Orders">Comenzile, în ordinea încărcării.</param>
/// <param name="Loaded">Încărcarea, dacă s-a făcut.</param>
public sealed record Load(DateOnly PlanDate, string Key, string Title, Vehicle? Vehicle, IReadOnlyList<LoadOrder> Orders, Loaded? Loaded = null)
{
    /// <summary>Cheia cursei unei mașini („flota:7”); a unui transportator e cheia lui („platforma”).</summary>
    public static string VehicleKey(string vehicleId) => $"{Method.Flota.Value}:{vehicleId}";

    /// <summary>E cursa unei mașini din flotă (nu un transportator)?</summary>
    public bool IsFleet => Key.StartsWith($"{Method.Flota.Value}:", StringComparison.Ordinal);

    /// <summary>Mașina cursei („7” din „flota:7”), și când nu mai e în flotă; null la un transportator.</summary>
    public string? VehicleId => IsFleet ? Key[(Method.Flota.Value.Length + 1)..] : null;

    public LoadStatus Status => Loaded is not null ? LoadStatus.Loaded
        : Waiting.Count > 0 ? LoadStatus.Picking
        : LoadStatus.Ready;

    /// <summary>Comenzile care nu se pot încă încărca (neculese).</summary>
    public IReadOnlyList<LoadOrder> Waiting => [.. Orders.Where(o => !o.IsReady)];

    public int Parcels => Orders.Sum(o => o.Order.Packages.Count);

    /// <summary>Volumul comenzilor, în m³.</summary>
    public double M3 => Orders.Sum(o => o.Order.M3);

    /// <summary>Cât din volumul mașinii ocupă comenzile (0 la un transportator sau la o mașină scoasă din flotă).</summary>
    public double Fill => Vehicle is { CapacityM3: > 0 } vehicle ? M3 / vehicle.CapacityM3 : 0;
}
