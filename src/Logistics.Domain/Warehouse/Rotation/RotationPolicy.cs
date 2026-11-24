using Logistics.Domain.Settings;
using Logistics.Domain.Warehouse.Layout;
using Logistics.Domain.Warehouse.Products;

namespace Logistics.Domain.Warehouse.Rotation;

/// <summary>
/// Ce regulă de rotație are fiecare produs: cea de pe fișa lui (<see cref="ProductSheet.Rotation"/>),
/// altfel cea implicită din Setări. Și planul depozitului (drumul de culegere), pentru regulile care
/// țin de el. Se citesc la fiecare cerere: o fișă sau setările schimbate se văd la următorul pas.
/// </summary>
public sealed class RotationPolicy(IProductRepository products, SettingsStore settings, ILayoutStore layouts)
{
    /// <summary>Regula implicită (din Setări).</summary>
    public async Task<RotationRule> DefaultAsync(CancellationToken cancellationToken = default) =>
        (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Rotation;

    /// <summary>Regula unui produs.</summary>
    public async Task<RotationRule> ForAsync(string productCode, CancellationToken cancellationToken = default) =>
        (await ForAsync([productCode], cancellationToken).ConfigureAwait(false))[productCode];

    /// <summary>Regula fiecărui produs dat, după cod (toate codurile sunt în dicționar).</summary>
    public async Task<IReadOnlyDictionary<string, RotationRule>> ForAsync(IReadOnlyCollection<string> productCodes, CancellationToken cancellationToken = default)
    {
        var codes = productCodes.Distinct(StringComparer.Ordinal).ToList();
        var sheets = await products.ManyAsync(codes, cancellationToken).ConfigureAwait(false);
        RotationRule? standard = null;
        var rules = new Dictionary<string, RotationRule>(StringComparer.Ordinal);
        foreach (var code in codes)
        {
            rules[code] = StockRotation.Find(sheets.GetValueOrDefault(code)?.Rotation)
                ?? (standard ??= await DefaultAsync(cancellationToken).ConfigureAwait(false));
        }

        return rules;
    }

    /// <summary>Planul din configurația publicată (fără ea, <see cref="LayoutPlan.Empty"/>).</summary>
    public async Task<LayoutPlan> PlanAsync(CancellationToken cancellationToken = default) =>
        LayoutPlan.Of((await layouts.PublishedAsync(cancellationToken).ConfigureAwait(false))?.Layout);
}
