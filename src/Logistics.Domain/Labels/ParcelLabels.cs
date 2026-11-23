using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Orders;
using Logistics.Domain.Planning;

namespace Logistics.Domain.Labels;

/// <summary>
/// Foile din tiplă ale unei comenzi sau ale unei curse, cu transportul din planul de azi și
/// corecturile de mână. Aici se alege doar contextul; foaia o completează
/// <see cref="LabelFactory"/>, iar corecturile le păstrează <see cref="LabelCorrections"/>.
/// Fiecare corectură rămâne în istoric: câmpurile schimbate, înainte → după.
/// </summary>
public sealed class ParcelLabels(
    PlanService planning,
    IOrderRepository orders,
    LabelFactory factory,
    LabelCorrections corrections,
    TransportLookup transports,
    HistoryLog history)
{
    private DayPlan? day;

    /// <summary>Foile tuturor coletelor unei comenzi, cu corecturile salvate (null dacă nu există).</summary>
    public async Task<IReadOnlyList<ParcelLabel>?> ForOrderAsync(string number, DateOnly date, CancellationToken cancellationToken = default) =>
        await AutomaticAsync(number, date, cancellationToken).ConfigureAwait(false) is { } labels
            ? await corrections.ApplyToAsync(labels, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>Foile tuturor coletelor unei curse, în ordinea opririlor (null dacă duba nu are cursă).</summary>
    public async Task<TripLabels?> ForTripAsync(string vehicleId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var trip = (await DayAsync(cancellationToken).ConfigureAwait(false)).Plan.Trip(vehicleId);
        if (trip is null || trip.IsEmpty)
        {
            return null;
        }

        var sender = await SenderAsync(cancellationToken).ConfigureAwait(false);
        var labels = new List<ParcelLabel>();
        foreach (var stop in trip.Stops)
        {
            var sheets = factory.ForOrder(stop.Order, LabelTransport.OnTrip(trip, stop), sender, date);
            labels.AddRange(await corrections.ApplyToAsync(sheets, cancellationToken).ConfigureAwait(false));
        }

        return new TripLabels(trip, labels);
    }

    /// <summary>Câmpurile foii unui colet: valoarea de acum și cea automată (null dacă nu există).</summary>
    public async Task<LabelFields?> FieldsAsync(string order, int n, DateOnly date, CancellationToken cancellationToken = default)
    {
        var sheets = await AutomaticAsync(order, date, cancellationToken).ConfigureAwait(false) ?? [];
        if (n < 1 || n > sheets.Count)
        {
            return null;
        }
        var auto = sheets[n - 1];
        var now = (await corrections.ApplyToAsync(sheets, cancellationToken).ConfigureAwait(false))[n - 1];

        return new LabelFields(
            now.Code,
            n,
            now.Total,
            [.. Enum.GetValues<LabelField>().Select(f => new LabelFieldValue(f.Value, f.Level.Value, f.Label, now.Get(f), auto.Get(f)))]);
    }

    /// <summary>Foaia unui colet cu valorile din formular, fără să le salveze (null dacă nu există).</summary>
    public async Task<ParcelLabel?> PreviewAsync(string order, int n, DateOnly date, IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken = default)
    {
        var sheets = await AutomaticAsync(order, date, cancellationToken).ConfigureAwait(false) ?? [];

        return n >= 1 && n <= sheets.Count ? sheets[n - 1].With(CorrectionForm.Submit(input).Values) : null;
    }

    /// <summary>Salvează corecturile unui colet (ce e la fel ca datele automate nu se salvează).</summary>
    /// <param name="order">Comanda.</param>
    /// <param name="n">Coletul.</param>
    /// <param name="date">Data livrării de pe foaie.</param>
    /// <param name="values">Câmp → valoare (vezi <see cref="CorrectionForm"/>).</param>
    /// <param name="cancellationToken">Oprește salvarea.</param>
    public async Task SaveAsync(string order, int n, DateOnly date, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        var sheets = await AutomaticAsync(order, date, cancellationToken).ConfigureAwait(false) ?? [];
        if (n < 1 || n > sheets.Count)
        {
            return;
        }
        var before = (await corrections.ApplyToAsync(sheets, cancellationToken).ConfigureAwait(false))[n - 1];
        await corrections.SaveAsync(sheets[n - 1], values, cancellationToken).ConfigureAwait(false);
        var after = (await corrections.ApplyToAsync(sheets, cancellationToken).ConfigureAwait(false))[n - 1];
        await RememberAsync(HistoryAction.LabelCorrected, before, after, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Șterge corecturile coletului și pe cele ale comenzii lui.</summary>
    public async Task ResetAsync(string order, int n, DateOnly date, CancellationToken cancellationToken = default)
    {
        var sheets = await AutomaticAsync(order, date, cancellationToken).ConfigureAwait(false) ?? [];
        var before = n >= 1 && n <= sheets.Count ? (await corrections.ApplyToAsync(sheets, cancellationToken).ConfigureAwait(false))[n - 1] : null;
        await corrections.ResetAsync(order, n, cancellationToken).ConfigureAwait(false);
        if (before is not null)
        {
            await RememberAsync(HistoryAction.LabelReset, before, sheets[n - 1], cancellationToken).ConfigureAwait(false);
        }
    }

    public Task<IReadOnlyList<string>> EditedKeysAsync(CancellationToken cancellationToken = default) => corrections.EditedKeysAsync(cancellationToken);

    /// <summary>Pune în istoric câmpurile foii care s-au schimbat (nimic, dacă n-a schimbat nimic).</summary>
    private async Task RememberAsync(HistoryAction action, ParcelLabel before, ParcelLabel after, CancellationToken cancellationToken)
    {
        var fields = new JsonArray();
        foreach (var field in Enum.GetValues<LabelField>())
        {
            var (from, to) = (before.Get(field), after.Get(field));
            if (from != to)
            {
                fields.Add(new JsonObject
                {
                    ["field"] = field.Value,
                    ["label"] = field.Label,
                    ["level"] = field.Level.Value,
                    ["from"] = from,
                    ["to"] = to,
                });
            }
        }
        if (fields.Count > 0)
        {
            await history.RecordAsync(action, after.Code, new JsonObject { ["fields"] = fields }, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Foile completate automat, fără corecturi (null dacă nu există comanda).</summary>
    private async Task<IReadOnlyList<ParcelLabel>?> AutomaticAsync(string number, DateOnly date, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(number, cancellationToken).ConfigureAwait(false);
        if (order is null)
        {
            return null;
        }

        return factory.ForOrder(
            order,
            await TransportOfAsync(number, cancellationToken).ConfigureAwait(false),
            await SenderAsync(cancellationToken).ConfigureAwait(false),
            date);
    }

    /// <summary>Transportul comenzii: din planul de azi sau, dacă nu e în el, mâine sau din planul confirmat.</summary>
    private async Task<LabelTransport> TransportOfAsync(string number, CancellationToken cancellationToken)
    {
        var today = await DayAsync(cancellationToken).ConfigureAwait(false);
        var planned = today.Plan.Order(number);
        if (planned is null)
        {
            return new LabelTransport((await transports.FindAsync(today, [number], cancellationToken).ConfigureAwait(false))[number]);
        }
        var trip = planned.VehicleId is not null ? today.Plan.Trip(planned.VehicleId) : null;

        return new LabelTransport(planned.Transport(), planned.Stop, trip);
    }

    private async Task<Sender> SenderAsync(CancellationToken cancellationToken)
    {
        var settings = (await DayAsync(cancellationToken).ConfigureAwait(false)).Settings;

        return Sender.Of(settings.Company, settings.Depot);
    }

    /// <summary>Planul de azi, citit o dată pe cerere.</summary>
    private async Task<DayPlan> DayAsync(CancellationToken cancellationToken) =>
        day ??= await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
}

/// <summary>Foile unei curse: cursa și foile, în ordinea opririlor.</summary>
public sealed record TripLabels(Trip Trip, IReadOnlyList<ParcelLabel> Labels);

/// <summary>Câmpurile foii unui colet, pentru formularul de corecturi.</summary>
public sealed record LabelFields(string Code, int N, int Total, IReadOnlyList<LabelFieldValue> Fields)
{
    public JsonObject ToJson() => new()
    {
        ["code"] = Code,
        ["n"] = N,
        ["total"] = Total,
        ["fields"] = new JsonArray([.. Fields.Select(f => (JsonNode?)f.ToJson())]),
    };
}

/// <summary>Un câmp al foii: cheia, nivelul, numele, ce scrie acum și ce ar scrie automat.</summary>
public sealed record LabelFieldValue(string Key, string Level, string Label, string Value, string Auto)
{
    public JsonObject ToJson() => new()
    {
        ["key"] = Key,
        ["level"] = Level,
        ["label"] = Label,
        ["value"] = Value,
        ["auto"] = Auto,
    };
}
