namespace Logistics.Platform.Modules;

/// <summary>
/// Modulele instalate (<c>InstalledModules</c>, în gazdă), verificate la pornire: niciunul de
/// două ori, dependențele există și nu sunt în cerc, două pagini nu au aceeași adresă sau
/// scurtătură. O greșeală oprește aplicația, nu se vede abia când cineva deschide pagina.
/// </summary>
public sealed class ModuleCatalog
{
    private readonly OrderedDictionary<string, Module> modules = [];

    public ModuleCatalog(IEnumerable<Module> modules)
    {
        foreach (var module in modules)
        {
            if (!this.modules.TryAdd(module.Id, module))
            {
                throw new InvalidOperationException($"Modulul „{module.Id}” apare de două ori în lista modulelor.");
            }
        }
        foreach (var module in this.modules.Values)
        {
            foreach (var required in module.Requires)
            {
                if (!this.modules.ContainsKey(required))
                {
                    throw new InvalidOperationException($"Modulul „{module.Id}” are nevoie de „{required}”, care nu e în lista modulelor.");
                }
            }
            AssertNoCycle(module.Id, []);
        }
        AssertMenuIsUnambiguous();
    }

    /// <summary>Toate, în ordinea din listă.</summary>
    public IReadOnlyList<Module> All => [.. modules.Values];

    public Module Get(string id) =>
        modules.TryGetValue(id, out var module) ? module : throw new InvalidOperationException($"Nu există modulul „{id}”.");

    public Module? Find(string id) => modules.GetValueOrDefault(id);

    // două pagini nu pot avea aceeași adresă sau scurtătură, oricare ar fi modulele pornite
    // (altfel pornirea unui modul ar schimba ce deschide o scurtătură)
    private void AssertMenuIsUnambiguous()
    {
        var urls = new Dictionary<string, string>();
        var keys = new Dictionary<string, string>();
        foreach (var module in modules.Values)
        {
            foreach (var item in module.Menu)
            {
                if (!urls.TryAdd(item.Url, module.Id))
                {
                    throw new InvalidOperationException($"Adresa „{item.Url}” e în meniul a două module: „{urls[item.Url]}” și „{module.Id}”.");
                }
                if (item.Key is not null && !keys.TryAdd(item.Key, item.Label))
                {
                    throw new InvalidOperationException($"Scurtătura „{item.Shortcut}” e folosită de două pagini: „{keys[item.Key]}” și „{item.Label}”.");
                }
            }
        }
    }

    private void AssertNoCycle(string id, IReadOnlyList<string> seen)
    {
        if (seen.Contains(id))
        {
            throw new InvalidOperationException($"Modulele au nevoie unul de altul în cerc: {string.Join(" → ", [.. seen, id])}.");
        }
        foreach (var required in modules[id].Requires)
        {
            AssertNoCycle(required, [.. seen, id]);
        }
    }
}
