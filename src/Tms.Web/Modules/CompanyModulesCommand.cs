using System.Text;
using Tms.Web.Accounts;

namespace Tms.Web.Modules;

/// <summary>
/// Modulele firmei: le arată, le pornește sau le oprește. O instalare nouă are toate modulele.
/// <code>
/// dotnet Tms.Web.dll tms:module
/// dotnet Tms.Web.dll tms:module --opreste=history --opreste=etransport
/// dotnet Tms.Web.dll tms:module --porneste=labels   (pornește și ce îi trebuie)
/// dotnet Tms.Web.dll tms:module --toate
/// </code>
/// </summary>
/// <remarks>Ca <c>tms:module</c> din Laravel, fără firmă: o instalare e a unei singure firme.</remarks>
public sealed class CompanyModulesCommand(EnabledModules modules, ModuleChoice choice)
{
    public const string Name = "tms:module";

    private const string Usage = $"Folosire: {Name} [--porneste=modul] [--opreste=modul] [--toate]";

    public async Task<int> RunAsync(IReadOnlyList<string> args, ITerminal terminal)
    {
        if (Parse(args) is not ({ } on, { } off, var all))
        {
            terminal.Error(Usage);

            return 1;
        }

        string[] optional = [.. modules.All.Where(m => m.Optional).Select(m => m.Id)];
        var unknown = on.Concat(off).Where(id => !optional.Contains(id)).ToList();
        if (unknown.Count > 0)
        {
            terminal.Error($"Module necunoscute sau care nu se pot opri: {string.Join(", ", unknown)}. Modulele: {string.Join(", ", optional)}.");

            return 1;
        }

        if (all)
        {
            await choice.SaveAsync(null).ConfigureAwait(false);
        }
        else if (on.Count > 0 || off.Count > 0)
        {
            var current = await choice.LoadAsync().ConfigureAwait(false);
            List<string> chosen = [.. current ?? optional];
            foreach (var id in on)
            {
                chosen.AddRange(WithRequirements(id));
            }
            // în ordinea din listă; cu toate alese, „toate” (null)
            string[] result = [.. optional.Where(id => chosen.Contains(id) && !off.Contains(id))];
            await choice.SaveAsync(result.SequenceEqual(optional) ? null : result).ConfigureAwait(false);
        }

        // starea citită din nou, ca după o repornire
        var fresh = new EnabledModules(new ModuleCatalog(modules.All), choice.LoadAsync);
        List<string[]> rows = [];
        foreach (var module in modules.All)
        {
            rows.Add(
            [
                module.Id,
                module.Title,
                await fresh.IsEnabledAsync(module.Id).ConfigureAwait(false) ? "pornit" : "oprit",
                module.Optional ? string.Join(", ", module.Requires) : "(mereu pornit)",
            ]);
        }
        terminal.Info(Table(["Modul", "Nume", "Stare", "Are nevoie de"], rows));

        return 0;
    }

    /// <summary>Modulul și, pe rând, tot de ce are nevoie.</summary>
    private IEnumerable<string> WithRequirements(string id) =>
        modules.Get(id).Requires.SelectMany(WithRequirements).Prepend(id);

    // --porneste=x (de mai multe ori), --opreste=y, --toate; altceva: null
    private static (List<string>? On, List<string>? Off, bool All) Parse(IReadOnlyList<string> args)
    {
        List<string> on = [];
        List<string> off = [];
        var all = false;
        foreach (var arg in args)
        {
            switch (arg.Split('=', 2))
            {
                case ["--porneste", var id] when id.Length > 0:
                    on.Add(id);
                    break;
                case ["--opreste", var id] when id.Length > 0:
                    off.Add(id);
                    break;
                case ["--toate"]:
                    all = true;
                    break;
                default:
                    return (null, null, false);
            }
        }

        return (on, off, all);
    }

    // ca tabelele din consola Laravel: +----+ și coloane aliniate
    private static string Table(string[] header, List<string[]> rows)
    {
        var widths = header.Select((h, i) => rows.Select(r => r[i].Length).Append(h.Length).Max()).ToArray();
        var line = "+" + string.Join("+", widths.Select(w => new string('-', w + 2))) + "+";
        string Row(string[] cells) => "| " + string.Join(" | ", cells.Select((c, i) => c.PadRight(widths[i]))) + " |";

        var table = new StringBuilder().AppendLine(line).AppendLine(Row(header)).AppendLine(line);
        foreach (var row in rows)
        {
            table.AppendLine(Row(row));
        }

        return table.Append(line).ToString();
    }
}
