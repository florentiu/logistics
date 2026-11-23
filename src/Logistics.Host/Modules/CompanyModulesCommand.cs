using Logistics.Host.Infrastructure;
using Logistics.Platform.Modules;


namespace Logistics.Host.Modules;

/// <summary>
/// Modulele firmei (<c>modules</c>, <see cref="InstallationCommands"/>): le arată, le pornește sau le
/// oprește. O instalare nouă are toate modulele. Un modul pornit își pornește și modulele de
/// care are nevoie.
/// </summary>
public sealed class CompanyModulesCommand(EnabledModules modules, ModuleChoice choice)
{
    public async Task<int> RunAsync(IReadOnlyList<string> enable, IReadOnlyList<string> disable, bool all, ITerminal terminal, CancellationToken cancellationToken = default)
    {
        string[] optional = [.. modules.All.Where(m => m.Optional).Select(m => m.Id)];
        var unknown = enable.Concat(disable).Where(id => !optional.Contains(id)).ToList();
        if (unknown.Count > 0)
        {
            await terminal.Error.WriteLineAsync(
                $"Module necunoscute sau care nu se pot opri: {string.Join(", ", unknown)}. Modulele: {string.Join(", ", optional)}.").ConfigureAwait(false);

            return 1;
        }

        if (all)
        {
            await choice.SaveAsync(null, cancellationToken).ConfigureAwait(false);
        }
        else if (enable.Count > 0 || disable.Count > 0)
        {
            var current = await choice.LoadAsync(cancellationToken).ConfigureAwait(false);
            List<string> chosen = [.. current ?? optional];
            foreach (var id in enable)
            {
                chosen.AddRange(WithRequirements(id));
            }
            // în ordinea din listă; cu toate alese, „toate” (null)
            string[] result = [.. optional.Where(id => chosen.Contains(id) && !disable.Contains(id))];
            await choice.SaveAsync(result.SequenceEqual(optional) ? null : result, cancellationToken).ConfigureAwait(false);
        }

        // starea citită din nou, ca după o repornire
        var fresh = new EnabledModules(new ModuleCatalog(modules.All), choice.LoadAsync);
        List<string[]> rows = [["Modul", "Nume", "Stare", "Are nevoie de"]];
        foreach (var module in modules.All)
        {
            rows.Add(
            [
                module.Id,
                module.Title,
                await fresh.IsEnabledAsync(module.Id, cancellationToken).ConfigureAwait(false) ? "pornit" : "oprit",
                module.Optional ? string.Join(", ", module.Requires) : "(mereu pornit)",
            ]);
        }
        var widths = Enumerable.Range(0, rows[0].Length).Select(i => rows.Max(row => row[i].Length)).ToArray();
        foreach (var row in rows)
        {
            await terminal.Output.WriteLineAsync(string.Join("  ", row.Select((cell, i) => cell.PadRight(widths[i]))).TrimEnd()).ConfigureAwait(false);
        }

        return 0;
    }

    /// <summary>Modulul și, pe rând, tot de ce are nevoie.</summary>
    private IEnumerable<string> WithRequirements(string id) =>
        modules.Get(id).Requires.SelectMany(WithRequirements).Prepend(id);
}
