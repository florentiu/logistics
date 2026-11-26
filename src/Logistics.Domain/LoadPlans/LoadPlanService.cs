using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Products;

namespace Logistics.Domain.LoadPlans;

/// <summary>
/// Simulările de încărcare: cât încape într-un container sau într-o remorcă, înainte de comandă.
/// Așezarea (automată sau mutată de mână) o face pagina (<c>Assets/app/packing.js</c>); aici se
/// salvează, după regulile din <see cref="LoadPlanRules"/>.
/// </summary>
/// <remarks>
/// Felul spațiului, caroseria și numele lui vin mereu din <see cref="CargoSpaces"/>, după cheie; măsurile,
/// ușa (unde spațiul are una) și sarcina utilă sunt ale simulării. O salvare peste o versiune veche
/// (două ferestre, doi oameni) e refuzată cu <see cref="ConcurrentChangeException"/>.
/// </remarks>
public sealed class LoadPlanService(ILoadPlanRepository plans, IProductRepository products, TimeProvider clock, ICurrentUser user)
{
    /// <summary>Câte produse din fișe se dau la o căutare.</summary>
    public const int ProductResults = 20;

    public Task<IReadOnlyList<LoadPlan>> AllAsync(CancellationToken cancellationToken = default) => plans.AllAsync(cancellationToken);

    /// <exception cref="LoadPlanNotFoundException">Simularea nu există.</exception>
    public async Task<LoadPlan> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await plans.FindAsync(id, cancellationToken).ConfigureAwait(false) ?? throw NotFound();

    /// <summary>O simulare nouă, goală, în spațiul standard cu cheia dată.</summary>
    /// <exception cref="InvalidLoadPlanException">Numele lipsește sau spațiul nu există.</exception>
    public Task<LoadPlan> CreateAsync(string name, string spaceKey, CancellationToken cancellationToken = default)
    {
        var space = CargoSpaces.Find(spaceKey) ?? throw Invalid(["Alege containerul sau camionul."]);

        return SaveAsync(new LoadPlan { Name = name, Space = space }, cancellationToken);
    }

    /// <summary>Salvează simularea (una cu id, peste versiunea citită de pagină).</summary>
    /// <exception cref="InvalidLoadPlanException">Ceva nu respectă regulile: nu se salvează nimic.</exception>
    /// <exception cref="LoadPlanNotFoundException">Simularea a fost ștearsă.</exception>
    /// <exception cref="ConcurrentChangeException">S-a salvat între timp.</exception>
    public async Task<LoadPlan> SaveAsync(LoadPlan plan, CancellationToken cancellationToken = default)
    {
        var standard = CargoSpaces.Find(plan.Space.Key) ?? throw Invalid(["Alege containerul sau camionul."]);
        var named = plan with
        {
            Name = plan.Name.Trim(),
            Space = plan.Space with { Name = standard.Name, Kind = standard.Kind, Body = standard.Body, Door = standard.Door is null ? null : plan.Space.Door },
        };
        if (LoadPlanRules.Problems(named) is { Count: > 0 } problems)
        {
            throw Invalid(problems);
        }
        if (named.Id is { } id && await plans.FindAsync(id, cancellationToken).ConfigureAwait(false) is null)
        {
            throw NotFound();
        }

        return await plans.SaveAsync(named with { SavedAt = clock.GetLocalNow(), SavedBy = user.Actor.Name }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Produsele care se pot pune într-o simulare: cele cu paletul plin complet în fișă (laturile,
    /// greutatea, bucățile de pe el), după cod sau denumire, în ordinea codurilor; cel mult
    /// <see cref="ProductResults"/>.
    /// </summary>
    public async Task<IReadOnlyList<ProductSheet>> ProductsAsync(string query, CancellationToken cancellationToken = default)
    {
        var text = query.Trim();

        return
        [
            .. (await products.AllAsync(cancellationToken).ConfigureAwait(false))
                .Where(sheet => sheet.IsComplete
                    && (sheet.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || sheet.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
                .Take(ProductResults),
        ];
    }

    /// <exception cref="LoadPlanNotFoundException">Simularea nu există.</exception>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!await plans.DeleteAsync(id, cancellationToken).ConfigureAwait(false))
        {
            throw NotFound();
        }
    }

    private static InvalidLoadPlanException Invalid(IReadOnlyList<string> problems) =>
        new(problems.Count == 1 ? problems[0] : $"Simularea nu se poate salva: {problems.Count} probleme.", problems);

    private static LoadPlanNotFoundException NotFound() => new("Simularea nu mai există: poate a șters-o cineva.");
}
