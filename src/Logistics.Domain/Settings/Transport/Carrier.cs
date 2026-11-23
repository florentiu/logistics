using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace Logistics.Domain.Settings.Transport;

/// <summary>
/// Un transportator prin care pleacă coletele (o platformă de curierat, un curier), ales de
/// firmă în Setări. Cheia lui (<see cref="Id"/>) e cea din plan, din mutări și din planurile
/// confirmate („platforma”); de aceea nu se schimbă când se schimbă numele.
/// </summary>
/// <param name="Id">Cheia.</param>
/// <param name="Name">Numele, pentru oameni.</param>
/// <param name="PerParcel">Lei pe colet, pentru costul estimat (double, ca toate costurile din plan).</param>
/// <param name="Integration">O cheie din <see cref="Integrations"/>.</param>
/// <param name="Color">Culoarea din temă (1 … <see cref="Colors"/>).</param>
/// <param name="Innoship">Ce cere integrarea Innoship, fără secrete; null pentru celelalte integrări.</param>
public sealed partial record Carrier(
    string Id,
    string Name,
    double PerParcel,
    string Integration = Carrier.Manual,
    int Color = 1,
    InnoshipOptions? Innoship = null)
{
    public const string Manual = "manual";

    public const string InnoshipIntegration = "innoship";

    /// <summary>Câte culori de transportator are fiecare temă (--app-carrier-1 … 6).</summary>
    public const int Colors = 6;

    /// <summary>Cum se generează AWB-ul: de mână sau printr-o integrare (API) a transportatorului.</summary>
    public static IReadOnlyDictionary<string, string> Integrations { get; } = new ReadOnlyDictionary<string, string>(
        new OrderedDictionary<string, string>
        {
            [Manual] = "Manual (AWB scris de mână)",
            [InnoshipIntegration] = "Innoship (API)",
        });

    /// <summary>Tokenul culorii lui din temă („carrier-2”).</summary>
    public string ColorToken => $"carrier-{Color}";

    /// <summary>Numele cheii API a transportatorului în <see cref="Shared.ISecrets"/>.</summary>
    public string SecretKey => $"carrier.{Id}.apiKey";

    /// <summary>O cheie bună: litere mici, cifre și liniuță, cel mult 30, și nu a unei metode („flota”).</summary>
    public static bool IsValidId(string id) => ValidId().IsMatch(id) && Method.TryFrom(id) is null;

    /// <summary>Un transportator care nu mai e în Setări (șters între timp): îl arătăm după cheie.</summary>
    public static Carrier Unknown(string id) => new(id, id, 0);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,29}$")]
    private static partial Regex ValidId();
}
