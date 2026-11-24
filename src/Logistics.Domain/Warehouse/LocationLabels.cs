using Logistics.Domain.Labels;
using Logistics.Domain.Warehouse.Layout;

namespace Logistics.Domain.Warehouse;

/// <summary>
/// Eticheta unei locații, de lipit pe grinda de sub ea (sau la zona de recepție, de expediere):
/// codul mare, rândul, coloana și nivelul, clasa de marfă a rândului (din configurația publicată)
/// și codul QR. În QR e doar codul locației („A-01-2”): un scanner îl scrie unde e cursorul
/// (raftul la depozitare sau la mutare, căutarea aplicației).
/// </summary>
/// <param name="Code">Codul locației.</param>
/// <param name="Title">Pentru oameni: codul raftului sau „Recepție”, „Expediere”.</param>
/// <param name="Row">Rândul (gol la zone).</param>
/// <param name="Column">Coloana (0 la zone).</param>
/// <param name="Level">Nivelul (0 la zone).</param>
/// <param name="Qr">Codul QR, ca SVG.</param>
/// <param name="ClassName">Clasa de marfă a locației; null: orice marfă.</param>
/// <param name="ClassColor">Culoarea clasei („#2563eb”).</param>
/// <param name="Exclusive">Clasa o primește doar pe ea.</param>
/// <param name="RackType">Felul raftului (<see cref="Rack.Types"/>): la stivuirea la sol, coloana e „locul”.</param>
public sealed record LocationLabel(string Code, string Title, string Row, int Column, int Level, string Qr, string? ClassName, string? ClassColor, bool Exclusive, string RackType = Rack.Pallet)
{
    public bool IsRack => Row.Length > 0;

    /// <summary>Cum se spune coloanei pe etichetă: „coloana” sau, la stivuirea la sol, „locul”.</summary>
    public string ColumnWord => RackType == Rack.Floor ? "locul" : "coloana";
}

/// <summary>Un rând de rafturi, pentru plăcuța de la capătul lui: coloanele, nivelurile, câte locații și clasa.</summary>
public sealed record RowSign(string Row, int FirstColumn, int LastColumn, int Levels, int Locations, string? ClassName, string? ClassColor);

/// <summary>Etichetele locațiilor: toate, ale unor rânduri sau ale unor coduri, în ordinea codurilor.</summary>
public sealed class LocationLabels(IWarehouseRepository warehouse, WarehouseService stock)
{
    /// <summary>
    /// Etichetele cerute: ale codurilor date, ale rândurilor date sau, fără niciuna, ale tuturor
    /// locațiilor (rafturile, apoi recepția și expedierea). Rafturile în ordinea codurilor.
    /// </summary>
    public async Task<IReadOnlyList<LocationLabel>> ForAsync(IReadOnlyCollection<string>? codes = null, IReadOnlyCollection<string>? rows = null, CancellationToken cancellationToken = default)
    {
        var plan = await stock.PlanAsync(cancellationToken).ConfigureAwait(false);
        var wantedCodes = codes is { Count: > 0 } ? codes.Select(c => c.Trim().ToUpperInvariant()).ToHashSet(StringComparer.Ordinal) : null;
        var wantedRows = rows is { Count: > 0 } ? rows.Select(r => r.Trim().ToUpperInvariant()).ToHashSet(StringComparer.Ordinal) : null;

        return
        [
            .. (await warehouse.LocationsAsync(cancellationToken).ConfigureAwait(false))
                .Where(location => wantedCodes?.Contains(location.Code)
                    ?? (wantedRows is null || (location.IsRack && wantedRows.Contains(location.Row))))
                .Select(location => Label(location, plan)),
        ];
    }

    /// <summary>Plăcuțele rândurilor (toate sau cele date), câte una pe rând, în ordinea rândurilor.</summary>
    public async Task<IReadOnlyList<RowSign>> RowsAsync(IReadOnlyCollection<string>? rows = null, CancellationToken cancellationToken = default)
    {
        var labels = await ForAsync(null, rows, cancellationToken).ConfigureAwait(false);

        return
        [
            .. labels.Where(label => label.IsRack).GroupBy(label => label.Row, StringComparer.Ordinal).Select(row =>
            {
                var first = row.First();
                return new RowSign(row.Key, row.Min(l => l.Column), row.Max(l => l.Column), row.Select(l => l.Level).Distinct().Count(), row.Count(), first.ClassName, first.ClassColor);
            }),
        ];
    }

    private static LocationLabel Label(Location location, LayoutPlan plan)
    {
        var storageClass = location.IsRack ? plan.ClassAt(location.Code) : null;

        return new LocationLabel(
            location.Code,
            location.Title,
            location.IsRack ? location.Row : "",
            location.Column,
            location.Level,
            QrSvg.Render(location.Code),
            storageClass?.Name,
            storageClass?.Color,
            storageClass?.IsExclusive ?? false,
            location.IsRack ? plan.TypeAt(location.Code) : Rack.Pallet);
    }
}
