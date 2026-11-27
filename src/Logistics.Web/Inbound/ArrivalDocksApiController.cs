using System.Globalization;
using Logistics.Domain.Inbound;
using Logistics.Domain.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// <c>GET /api/arrivals/docks?date=</c>: pagina Rampe, ziua dată (fără ea, azi): o linie pe fiecare rampă a
/// depozitului, cu programările zilei (fără cele anulate) așezate pe ore, și una „Fără rampă” (numărul 0)
/// pentru sosirile fără rampă sau cu una care nu mai e în configurația depozitului. Azi, și ce se descarcă
/// acum la fiecare rampă, câte sunt libere și unde e „acum” pe fereastră.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class ArrivalDocksApiController(IArrivalRepository arrivals, IDocks docks, InboundService inbound, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/arrivals/docks")]
    [ProducesResponseType<DocksResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<DocksResponse> GetAsync([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var now = clock.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        var day = date ?? today;
        IReadOnlyList<Arrival> planned = [.. (await arrivals.OfDayAsync(day, cancellationToken).ConfigureAwait(false)).Where(a => a.Status != ArrivalStatus.Cancelled)];
        var numbers = await docks.NumbersAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, Arrival> active = [];
        if (day == today)
        {
            foreach (var arrival in await arrivals.UnloadingAsync(cancellationToken).ConfigureAwait(false))
            {
                if (numbers.Contains(arrival.Dock!.Value))
                {
                    active.TryAdd(arrival.Dock.Value, arrival);
                }
            }
        }

        return DocksResponse.For(planned, numbers, inbound.Rules, day, now, active);
    }
}

/// <summary>
/// Rampele unei zile (<c>Date</c>, yyyy-MM-dd): fereastra (06:00–20:00, lărgită la ore întregi dacă o
/// programare iese din ea) și câte ore are, câte sosiri sunt, iar azi „acum” și unde e pe fereastră (procent;
/// null în altă zi sau în afara ferestrei) și câte rampe sunt libere (null în altă zi); apoi liniile.
/// </summary>
public sealed record DocksResponse(
    string Date,
    DateTimeOffset Start,
    DateTimeOffset End,
    int Hours,
    int Arrivals,
    DateTimeOffset? Now,
    double? NowLeft,
    int? Free,
    IReadOnlyList<DockLaneEntry> Lanes)
{
    /// <summary>Sosirile zilei (fără cele anulate) pe rampele date, pe fereastra zilei.</summary>
    public static DocksResponse For(IReadOnlyList<Arrival> arrivals, IReadOnlyList<int> docks, InboundRules rules, DateOnly date,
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

        var window = new Window(start, end);
        var today = DateOnly.FromDateTime(now.DateTime) == date;
        var showsNow = today && now >= start && now <= end;
        var byDock = arrivals.ToLookup(arrival => arrival.Dock is { } dock && docks.Contains(dock) ? dock : 0);
        var lanes = byDock.Contains(0) ? docks.Append(0) : docks;

        return new DocksResponse(
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            start,
            end,
            (int)(window.Span / 3600),
            arrivals.Count,
            showsNow ? now : null,
            showsNow ? window.X(now) : null,
            today ? docks.Count - active.Count : null,
            [.. lanes.Select(dock => DockLaneEntry.Layout(dock, byDock[dock], active.GetValueOrDefault(dock), window, rules, now))]);
    }

    // ora întreagă a momentului (plus câteva ore), ora României
    private static DateTimeOffset Hour(DateTimeOffset time, int plus) =>
        RomanianClock.At(time.DateTime.Date.AddHours(time.Hour + plus));
}

/// <summary>Fereastra zilei: unde e un moment pe ea, în procente (0–100, cu cel mult 3 zecimale).</summary>
internal sealed record Window(DateTimeOffset Start, DateTimeOffset End)
{
    public long Span => Math.Max(1, End.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds());

    public double X(DateTimeOffset time) => Percent(Math.Clamp((double)(time.ToUnixTimeSeconds() - Start.ToUnixTimeSeconds()) / Span, 0, 1) * 100);

    public static double Percent(double value) => Math.Round(value, 3);
}

/// <summary>
/// O rampă (0: fără rampă): câte rânduri îi trebuie ca programările care se suprapun să nu se acopere, ce se
/// descarcă acum la ea (doar azi) și programările.
/// </summary>
public sealed record DockLaneEntry(int Number, int Tracks, DockActiveEntry? Active, IReadOnlyList<DockSlotEntry> Slots)
{
    // Fiecare programare ocupă primul rând în care încape, inclusiv lățimea minimă vizibilă.
    internal static DockLaneEntry Layout(int dock, IEnumerable<Arrival> arrivals, Arrival? active, Window window, InboundRules rules, DateTimeOffset now)
    {
        List<double> trackEnds = [];
        List<DockSlotEntry> slots = [];
        foreach (var arrival in arrivals)
        {
            var left = window.X(arrival.ExpectedAt);
            var right = Math.Max(left + 0.5, window.X(arrival.SlotEnd));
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
            slots.Add(DockSlotEntry.From(arrival, rules, now, left, Window.Percent(right - left), track));
        }

        return new DockLaneEntry(dock, Math.Max(1, trackEnds.Count), active is null ? null : new DockActiveEntry(active.Id!.Value, active.Number), slots);
    }
}

/// <summary>Sosirea care se descarcă acum la rampă.</summary>
public sealed record DockActiveEntry(int Id, string Number);

/// <summary>
/// O programare: avizul, furnizorul, intervalul, starea pentru culoare (<c>late</c>, <c>done</c>: recepționată
/// sau plecată, altfel cheia stării) și numele ei, unde e pe fereastră (începutul și lățimea, în procente) și
/// rândul ei pe rampă.
/// </summary>
public sealed record DockSlotEntry(
    int Id,
    string Number,
    string Supplier,
    DateTimeOffset ExpectedAt,
    DateTimeOffset SlotEnd,
    string State,
    string Title,
    double Left,
    double Width,
    int Track)
{
    internal static DockSlotEntry From(Arrival arrival, InboundRules rules, DateTimeOffset now, double left, double width, int track)
    {
        var late = arrival.MinutesLate(now) > rules.GraceMinutes;
        var state = late ? "late"
            : arrival.Status is ArrivalStatus.Received or ArrivalStatus.Departed ? "done"
            : arrival.Status.Value;

        return new DockSlotEntry(arrival.Id!.Value, arrival.Number, arrival.Supplier, arrival.ExpectedAt, arrival.SlotEnd, state, late ? "Întârzie" : arrival.Status.Title, left, width, track);
    }
}
