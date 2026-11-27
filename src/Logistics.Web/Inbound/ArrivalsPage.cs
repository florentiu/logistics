using System.Globalization;
using Logistics.Domain.Inbound;
using Logistics.Web.Shell;

namespace Logistics.Web.Inbound;

/// <summary>Pagina Sosiri: sosirile zilei după filtre, pe pagini, și câte are ziua din fiecare stare.</summary>
/// <param name="Arrivals">Sosirile paginii, dintre cele ale zilei care se potrivesc cu filtrele.</param>
/// <param name="Total">Câte are ziua, fără filtre.</param>
/// <param name="Counts">Stare → câte sosiri are ziua.</param>
/// <param name="Docks">Rampele depozitului, crescător.</param>
/// <param name="Rules">Toleranța și așteptarea la poartă.</param>
/// <param name="Now">Acum (ora României).</param>
/// <param name="Date">Ziua arătată.</param>
/// <param name="Status">Starea aleasă, sau null (toate).</param>
/// <param name="Query">Ce s-a căutat, așa cum s-a scris.</param>
/// <param name="Pager">Paginarea sosirilor găsite.</param>
public sealed record ArrivalsPage(
    IReadOnlyList<Arrival> Arrivals,
    int Total,
    IReadOnlyDictionary<ArrivalStatus, int> Counts,
    IReadOnlyList<int> Docks,
    InboundRules Rules,
    DateTimeOffset Now,
    DateOnly Date,
    ArrivalStatus? Status,
    string Query,
    Pager Pager)
{
    public string Day => Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Adresa listei pe aceeași zi, cu starea și, opțional, căutarea.</summary>
    public string Link(ArrivalStatus? status, bool keepFilters = true) =>
        "inbound" + QueryString.Create(
            new[] { ("date", Day), ("status", status?.Value ?? ""), ("q", keepFilters ? Query : "") }
                .Where(p => p.Item2.Length > 0)
                .Select(p => KeyValuePair.Create(p.Item1, (string?)p.Item2)));

    /// <summary>
    /// Ce arată coloana Stare: întârzierea camionului, așteptarea lui la poartă, diferențele
    /// nelămurite, altfel starea sosirii. Tonul e culoarea (danger, warning, ...).
    /// </summary>
    public (string Tone, string Text) StateOf(Arrival arrival)
    {
        var late = arrival.MinutesLate(Now);
        var waiting = arrival.MinutesAtGate(Now);
        if (late > Rules.GraceMinutes)
        {
            return ("danger", $"Întârzie {late} min");
        }
        if (waiting >= Rules.GateWaitMinutes)
        {
            return ("warning", $"La poartă de {waiting} min");
        }

        return arrival.HasOpenIssues
            ? ("danger", $"{arrival.Status.Title} · cu diferențe")
            : (arrival.Status.Tone, arrival.Status.Title);
    }
}
