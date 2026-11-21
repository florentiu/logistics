using System.Globalization;
using Tms.Inbound;
using Tms.Shared;

namespace Tms.Web.Modules.Inbound.Http;

/// <summary>
/// Pagina Rampe: o linie pe rampă (și una „Fără rampă”, dacă e cazul), cu programările zilei
/// pe ore. Fereastra e 06:00–20:00, lărgită la ore întregi dacă o programare iese din ea.
/// Pozițiile sunt procente din fereastră, în stilurile elementelor.
/// </summary>
public sealed class DocksPage
{
    private readonly Dictionary<int, List<Arrival>> lanes = [];

    private DocksPage(IReadOnlyList<Arrival> arrivals, InboundRules rules, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, DateOnly date)
    {
        Arrivals = arrivals;
        Rules = rules;
        Start = start;
        End = end;
        Now = now;
        Date = date;
        foreach (var arrival in arrivals)
        {
            var dock = arrival.Dock ?? 0;
            if (!lanes.TryGetValue(dock, out var lane))
            {
                lanes[dock] = lane = [];
            }
            lane.Add(arrival);
        }
    }

    public IReadOnlyList<Arrival> Arrivals { get; }

    public InboundRules Rules { get; }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public DateTimeOffset Now { get; }

    public DateOnly Date { get; }

    /// <summary>Sosirile zilei (fără cele anulate), pe fereastra zilei.</summary>
    public static DocksPage For(IReadOnlyList<Arrival> arrivals, InboundRules rules, DateOnly date, DateTimeOffset now)
    {
        var start = RomanianClock.At(date.ToDateTime(new TimeOnly(6, 0)));
        var end = RomanianClock.At(date.ToDateTime(new TimeOnly(20, 0)));
        foreach (var arrival in arrivals)
        {
            var hour = Hour(arrival.ExpectedAt, 0);
            start = hour < start ? hour : start;
            var last = arrival.SlotEnd;
            var rounded = last.Minute == 0 ? last : Hour(last, 1);
            end = rounded > end ? rounded : end;
        }

        return new DocksPage(arrivals, rules, start, end, now, date);
    }

    /// <summary>Câte ore are fereastra.</summary>
    public long Hours => Span / 3600;

    /// <summary>Rampele depozitului, plus „Fără rampă” (0) dacă o sosire n-are una.</summary>
    public IReadOnlyList<int> Docks => [.. Rules.DockNumbers, .. lanes.ContainsKey(0) ? new[] { 0 } : []];

    /// <summary>Linia „acum” se vede doar azi, cât e în fereastră.</summary>
    public bool ShowsNow => DateOnly.FromDateTime(Now.DateTime) == Date && Now >= Start && Now <= End;

    public IReadOnlyList<Arrival> Lane(int dock) => lanes.TryGetValue(dock, out var lane) ? lane : [];

    /// <summary>Unde e ora în fereastră, în procente (0–100).</summary>
    public double X(DateTimeOffset time) =>
        Math.Clamp((double)(time.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds()) / Span, 0, 1) * 100;

    /// <summary>Unde e eticheta orei <paramref name="hour"/> (de la începutul ferestrei), în procente.</summary>
    public string HourLeft(int hour) => Percent((double)hour / Hours * 100);

    /// <summary>Unde e linia „acum”, în procente.</summary>
    public string NowLeft => Percent(X(Now));

    /// <summary>Locul și lățimea programării (cel puțin 0,5%, ca să se vadă).</summary>
    public string SlotStyle(Arrival arrival) =>
        $"left: {Percent(X(arrival.ExpectedAt))}%; width: {Percent(Math.Max(0.5, X(arrival.SlotEnd) - X(arrival.ExpectedAt)))}%";

    /// <summary>Culoarea programării: întârziată, recepționată (sau plecată), altfel starea ei.</summary>
    public string StateOf(Arrival arrival) =>
        arrival.MinutesLate(Now) > Rules.GraceMinutes ? "late"
        : arrival.Status is ArrivalStatus.Received or ArrivalStatus.Departed ? "done"
        : arrival.Status.Value;

    private long Span => Math.Max(1, End.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds());

    // ora întreagă a momentului (plus câteva ore), ora României
    private static DateTimeOffset Hour(DateTimeOffset time, int plus) =>
        RomanianClock.At(time.DateTime.Date.AddHours(time.Hour + plus));

    /// <summary>Un procent pentru CSS: cu punct, cel mult 3 zecimale („42.857”).</summary>
    private static string Percent(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
