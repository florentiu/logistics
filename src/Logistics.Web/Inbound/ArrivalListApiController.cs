using System.Globalization;
using System.Text.Json.Serialization;
using Logistics.Domain.Inbound;
using Logistics.Web.Search;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Inbound;

/// <summary>
/// <c>GET /api/arrivals?date=&amp;status=&amp;q=&amp;page=</c>: lista paginii Sosiri, sosirile zilei (fără zi,
/// azi) în ordinea programării, câte 50 pe pagină, după stare și căutare (aviz, furnizor sau număr auto,
/// fără diacritice); o stare necunoscută e ca lipsă, iar o pagină de după ultima dă ultima pagină. Cu
/// meniul stărilor zilei, rampele depozitului și, pentru fiecare sosire, ce arată coloana Stare și pasul
/// următor.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class ArrivalListApiController(IArrivalRepository arrivals, IDocks docks, InboundService inbound, TimeProvider clock) : ControllerBase
{
    [HttpGet("api/arrivals")]
    [ProducesResponseType<ArrivalsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ArrivalsResponse> GetAsync(
        [FromQuery] DateOnly? date,
        [FromQuery] string? status,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetLocalNow();
        var day = date ?? DateOnly.FromDateTime(now.DateTime);
        var all = await arrivals.OfDayAsync(day, cancellationToken).ConfigureAwait(false);
        var chosen = ArrivalStatus.TryFrom(status ?? "");
        var text = AppSearch.Normalize(q ?? "");
        List<Arrival> found =
        [
            .. all.Where(a => (chosen is null || a.Status == chosen)
                && (text.Length == 0 || AppSearch.Normalize($"{a.Number} {a.Supplier} {a.Plate}").Contains(text, StringComparison.Ordinal))),
        ];
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((found.Count + per - 1) / per, 1));

        return new ArrivalsResponse(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            [.. found.Skip((current - 1) * per).Take(per).Select(a => ArrivalEntry.From(a, inbound.Rules, now))],
            found.Count,
            current,
            per,
            all.Count,
            chosen?.Value,
            [.. Enum.GetValues<ArrivalStatus>().Select(s => new StatusCount(s.Value, s.Title, s.Tone, all.Count(a => a.Status == s)))],
            await docks.NumbersAsync(cancellationToken).ConfigureAwait(false));
    }
}

/// <summary>
/// O pagină din sosirile zilei (<c>Date</c>, yyyy-MM-dd): <c>Found</c> găsite din <c>Total</c>, starea aleasă
/// (null: toate), meniul stărilor zilei și rampele depozitului, crescător.
/// </summary>
public sealed record ArrivalsResponse(
    string Date,
    IReadOnlyList<ArrivalEntry> Arrivals,
    int Found,
    int Page,
    int PerPage,
    int Total,
    string? Status,
    IReadOnlyList<StatusCount> Statuses,
    IReadOnlyList<int> Docks);

/// <summary>
/// O sosire: avizul, furnizorul, numărul auto, rampa, intervalul programat, câte produse are, ce arată
/// coloana Stare, dacă e recepționată (atunci recepția se deschide din aviz), pasul următor și dacă avizul
/// se mai poate anula.
/// </summary>
public sealed record ArrivalEntry(
    int Id,
    string Number,
    string Supplier,
    string? Plate,
    int? Dock,
    DateTimeOffset ExpectedAt,
    DateTimeOffset SlotEnd,
    int Products,
    ArrivalState State,
    bool Received,
    ArrivalAction Action,
    bool Cancellable)
{
    public static ArrivalEntry From(Arrival arrival, InboundRules rules, DateTimeOffset now) => new(
        arrival.Id!.Value,
        arrival.Number,
        arrival.Supplier,
        arrival.Plate,
        arrival.Dock,
        arrival.ExpectedAt,
        arrival.SlotEnd,
        arrival.Lines.Count,
        ArrivalState.Of(arrival, rules, now),
        arrival.ReceivedAt is not null,
        arrival.Status switch
        {
            ArrivalStatus.Scheduled => ArrivalAction.CheckIn,
            ArrivalStatus.AtGate => ArrivalAction.Dock,
            ArrivalStatus.Unloading => ArrivalAction.Receive,
            ArrivalStatus.Received => ArrivalAction.Depart,
            _ => ArrivalAction.Details,
        },
        arrival.Status == ArrivalStatus.Scheduled);
}

/// <summary>Ce arată coloana Stare: culoarea (danger, warning, accent, success sau neutră, "") și textul.</summary>
public sealed record ArrivalState(string Tone, string Title)
{
    /// <summary>
    /// Întârzierea camionului, așteptarea lui la poartă, diferențele nelămurite, altfel starea sosirii.
    /// </summary>
    public static ArrivalState Of(Arrival arrival, InboundRules rules, DateTimeOffset now)
    {
        var late = arrival.MinutesLate(now);
        var waiting = arrival.MinutesAtGate(now);
        if (late > rules.GraceMinutes)
        {
            return new("danger", $"Întârzie {late} min");
        }
        if (waiting >= rules.GateWaitMinutes)
        {
            return new("warning", $"La poartă de {waiting} min");
        }

        return arrival.HasOpenIssues
            ? new("danger", $"{arrival.Status.Title} · cu diferențe")
            : new(arrival.Status.Tone, arrival.Status.Title);
    }
}

/// <summary>Pasul următor al unei sosiri.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ArrivalAction>))]
public enum ArrivalAction
{
    /// <summary>Camionul a sosit la poartă (cu numărul lui).</summary>
    [JsonStringEnumMemberName("checkIn")]
    CheckIn,

    /// <summary>Camionul trage la rampă.</summary>
    [JsonStringEnumMemberName("dock")]
    Dock,

    /// <summary>Recepția, cât se descarcă.</summary>
    [JsonStringEnumMemberName("receive")]
    Receive,

    /// <summary>Camionul a plecat.</summary>
    [JsonStringEnumMemberName("depart")]
    Depart,

    /// <summary>Doar detaliile (plecată sau anulată).</summary>
    [JsonStringEnumMemberName("details")]
    Details,
}
