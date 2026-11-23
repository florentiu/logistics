namespace Logistics.Web.Shell;

/// <summary>
/// Navigarea aplicației, din paginile din <see cref="Menu"/>: secțiunile
/// (<see cref="Section"/>), în ordinea din <see cref="Area"/>, fiecare cu paginile ei. Din ea se
/// fac bara de sus (secțiunile), taburile secțiunii curente, meniul contului (Administrare) și
/// panoul cu toate paginile. Pagina principală (/) nu e în nicio secțiune: o deschide numele firmei din
/// bara de sus.
/// </summary>
public sealed class Navigation
{
    public Navigation(IReadOnlyList<MenuItem> menu) =>
        Sections = [.. menu.GroupBy(page => page.Area).Select(pages => new Section(pages.Key, [.. pages]))];

    /// <summary>Navigarea aplicației: toate paginile din <see cref="Menu"/>.</summary>
    public static Navigation Default { get; } = new(Menu.All);

    /// <summary>Toate secțiunile cu pagini, în ordine.</summary>
    public IReadOnlyList<Section> Sections { get; }

    /// <summary>Secțiunile din bara de sus.</summary>
    public IReadOnlyList<Section> Bar => [.. Sections.Where(s => s.Area.InShellBar)];

    /// <summary>Secțiunile din meniul contului (Administrare).</summary>
    public IReadOnlyList<Section> Account => [.. Sections.Where(s => !s.Area.InShellBar)];

    /// <summary>Pagina de la adresa dată („planning”, „labels/x”) sau null (pagina principală, o adresă fără pagină).</summary>
    public MenuItem? PageAt(string path)
    {
        MenuItem? found = null;
        foreach (var page in Sections.SelectMany(s => s.Pages))
        {
            if (IsActive(page.Url, path) && page.Url.Length > (found?.Url.Length ?? 0))
            {
                found = page; // cea mai lungă adresă care se potrivește: pagina, nu cea de deasupra ei
            }
        }

        return found;
    }

    /// <summary>Secțiunea paginii de la adresa dată, sau null.</summary>
    public Section? SectionOf(string path) =>
        PageAt(path) is { } page ? Sections.FirstOrDefault(s => s.Area == page.Area) : null;

    /// <summary>E pagina de la <paramref name="url"/> (sau una de sub ea) cea de la adresa <paramref name="path"/>?</summary>
    public static bool IsActive(string url, string path)
    {
        path = path.Trim('/');

        return path == url || path.StartsWith(url + "/", StringComparison.Ordinal);
    }
}

/// <summary>O secțiune din navigare, cu paginile ei pornite (taburile de sub bara de sus).</summary>
/// <param name="Area">Secțiunea.</param>
/// <param name="Pages">Paginile, în ordinea taburilor (cel puțin una).</param>
public sealed record Section(Area Area, IReadOnlyList<MenuItem> Pages)
{
    /// <summary>Pagina în care intri când alegi secțiunea.</summary>
    public MenuItem First => Pages[0];
}
