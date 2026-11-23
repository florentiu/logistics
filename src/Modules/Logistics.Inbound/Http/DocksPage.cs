using System.Globalization;
using Logistics.Inbound.Domain;
using Logistics.Kernel;
using Logistics.Platform.Modules;
using Microsoft.AspNetCore.Http;

namespace Logistics.Inbound.Http;

public sealed record DockSlot(Arrival Arrival, string Style);

public sealed record DockLane(int Number, IReadOnlyList<DockSlot> Slots, int Tracks, Arrival? Active);

/// <summary>
/// Pagina Rampe: o linie pe rampă (și una „Fără rampă”, dacă e cazul), cu programările zilei
/// pe ore. Fereastra e 06:00–20:00, lărgită la ore întregi dacă o programare iese din ea.
/// Pozițiile sunt procente din fereastră, în stilurile elementelor.
/// </summary>
public sealed class DocksPage
{
    private DocksPage(IReadOnlyList<Arrival> arrivals, InboundRules rules, DateTimeOffset start,
        DateTimeOffset end, DateTimeOffset now, DateOnly date, IReadOnlyDictionary<int, Arrival> active)
    {
        Arrivals = arrivals;
        Start = start;
        End = end;
        Now = now;
        Date = date;
        GraceMinutes = rules.GraceMinutes;
        var byDock = arrivals.ToLookup(arrival => arrival.Dock ?? 0);
        var docks = byDock.Contains(0) ? rules.DockNumbers.Append(0) : rules.DockNumbers;
        Lanes = [.. docks.Select(dock => Layout(dock, byDock[dock], active.GetValueOrDefault(dock)))];
        Free = rules.Docks - active.Count;
    }

    public IReadOnlyList<Arrival> Arrivals { get; }

    public IReadOnlyList<DockLane> Lanes { get; }

    private int GraceMinutes { get; }

    public int Free { get; }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public DateTimeOffset Now { get; }

    public DateOnly Date { get; }

    /// <summary>Sosirile zilei (fără cele anulate), pe fereastra zilei.</summary>
    public static DocksPage For(IReadOnlyList<Arrival> arrivals, InboundRules rules, DateOnly date,
        DateTimeOffset now, IReadOnlyDictionary<int, Arrival> active)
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

        return new DocksPage(arrivals, rules, start, end, now, date, active);
    }

    /// <summary>Câte ore are fereastra.</summary>
    public long Hours => Span / 3600;

    public bool IsToday => DateOnly.FromDateTime(Now.DateTime) == Date;

    /// <summary>Linia „acum” se vede doar azi, cât e în fereastră.</summary>
    public bool ShowsNow => IsToday && Now >= Start && Now <= End;

    /// <summary>Unde e ora în fereastră, în procente (0–100).</summary>
    private double X(DateTimeOffset time) =>
        Math.Clamp((double)(time.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds()) / Span, 0, 1) * 100;

    /// <summary>Unde e eticheta orei <paramref name="hour"/> (de la începutul ferestrei), în procente.</summary>
    public string HourLeft(int hour) => Percent((double)hour / Hours * 100);

    /// <summary>Unde e linia „acum”, în procente.</summary>
    public string NowLeft => Percent(X(Now));

    /// <summary>Culoarea programării: întârziată, recepționată (sau plecată), altfel starea ei.</summary>
    public string StateOf(Arrival arrival) =>
        arrival.MinutesLate(Now) > GraceMinutes ? "late"
        : arrival.Status is ArrivalStatus.Received or ArrivalStatus.Departed ? "done"
        : arrival.Status.Value;

    private long Span => Math.Max(1, End.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds());

    // Fiecare programare ocupă primul rând în care încape, inclusiv lățimea minimă vizibilă.
    private DockLane Layout(int dock, IEnumerable<Arrival> arrivals, Arrival? active)
    {
        List<double> trackEnds = [];
        List<DockSlot> slots = [];
        foreach (var arrival in arrivals)
        {
            var left = X(arrival.ExpectedAt);
            var right = Math.Max(left + 0.5, X(arrival.SlotEnd));
            var track = trackEnds.FindIndex(end => end <= left);
            if (track < 0)
            {
                track = trackEnds.Count;
                trackEnds.Add(right);
            }
            else
            {
                trackEnds[track] = right;
            }
            slots.Add(new DockSlot(arrival, $"--slot-left: {Percent(left)}%; --slot-width: {Percent(right - left)}%; --track: {track}"));
        }
        return new DockLane(dock, slots, Math.Max(1, trackEnds.Count), active);
    }

    // ora întreagă a momentului (plus câteva ore), ora României
    private static DateTimeOffset Hour(DateTimeOffset time, int plus) =>
        RomanianClock.At(time.DateTime.Date.AddHours(time.Hour + plus));

    /// <summary>Un procent pentru CSS: cu punct, cel mult 3 zecimale („42.857”).</summary>
    private static string Percent(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
