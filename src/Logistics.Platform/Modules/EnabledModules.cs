namespace Logistics.Platform.Modules;

/// <summary>
/// Care module sunt pornite acum. Firma își alege modulele (<see cref="ModuleChoice"/>, null =
/// toate). Un modul e pornit dacă nu poate fi oprit (platforma) sau dacă firma l-a ales și sunt
/// pornite și cele de care are nevoie. Alegerea se citește o dată pe cerere.
/// </summary>
public sealed class EnabledModules(ModuleCatalog catalog, Func<CancellationToken, Task<IReadOnlyList<string>?>> chosen)
{
    private Task<IReadOnlyList<string>?>? loaded;

    /// <summary>Toate, în ordinea din listă.</summary>
    public IReadOnlyList<Module> All => catalog.All;

    public Module Get(string id) => catalog.Get(id);

    public async Task<bool> IsEnabledAsync(string id, CancellationToken cancellationToken = default)
    {
        if (catalog.Find(id) is not { } module)
        {
            return false;
        }
        if (!module.Optional)
        {
            return true;
        }
        if (await ChosenAsync(cancellationToken).ConfigureAwait(false) is { } list && !list.Contains(id))
        {
            return false;
        }
        foreach (var required in module.Requires)
        {
            if (!await IsEnabledAsync(required, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Cele pornite, în ordinea din listă.</summary>
    public async Task<IReadOnlyList<Module>> EnabledAsync(CancellationToken cancellationToken = default)
    {
        List<Module> enabled = [];
        foreach (var module in catalog.All)
        {
            if (await IsEnabledAsync(module.Id, cancellationToken).ConfigureAwait(false))
            {
                enabled.Add(module);
            }
        }

        return enabled;
    }

    /// <summary>Paginile modulelor pornite, în ordinea navigării: pe secțiuni (ordinea din <see cref="Area"/>), apoi după loc.</summary>
    public async Task<IReadOnlyList<MenuItem>> MenuAsync(CancellationToken cancellationToken = default) =>
    [
        .. (await EnabledAsync(cancellationToken).ConfigureAwait(false)).SelectMany(m => m.Menu).OrderBy(i => i.Area).ThenBy(i => i.Order),
    ];

    /// <summary>Sursele de căutare ale modulelor pornite (Ctrl K), în ordinea din listă.</summary>
    public async Task<IReadOnlyList<Type>> SearchSourcesAsync(CancellationToken cancellationToken = default) =>
        [.. (await EnabledAsync(cancellationToken).ConfigureAwait(false)).SelectMany(m => m.Search).Distinct()];

    /// <summary>Ce e de rezolvat, din modulele pornite, în ordinea din listă.</summary>
    public async Task<IReadOnlyList<Type>> AttentionSourcesAsync(CancellationToken cancellationToken = default) =>
        [.. (await EnabledAsync(cancellationToken).ConfigureAwait(false)).SelectMany(m => m.Attention).Distinct()];

    /// <summary>View-ul paginii principale: al primului modul pornit care are unul.</summary>
    public async Task<string?> HomeAsync(CancellationToken cancellationToken = default) =>
        (await EnabledAsync(cancellationToken).ConfigureAwait(false)).Select(m => m.Home).FirstOrDefault(h => h is not null);

    /// <summary>Furnizorii din bara de status ai modulelor pornite.</summary>
    public async Task<IReadOnlyList<string>> StatusProvidersAsync(CancellationToken cancellationToken = default) =>
        [.. (await EnabledAsync(cancellationToken).ConfigureAwait(false)).SelectMany(m => m.StatusBar).Distinct()];

    private Task<IReadOnlyList<string>?> ChosenAsync(CancellationToken cancellationToken) =>
        loaded ??= chosen(cancellationToken);
}
