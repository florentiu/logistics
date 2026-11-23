using System.Globalization;

namespace Logistics.Platform.Modules;

/// <summary>
/// O pagină din meniu: secțiunea, adresa (o cale fără „/” la capete, relativă la aplicație),
/// numele, numele pictogramei Tabler, locul în secțiune și scurtătura (G + literă).
/// </summary>
public sealed record MenuItem
{
    /// <summary>Scurtătura paginii principale (G A).</summary>
    public const string HomeKey = "a";

    public MenuItem(Area area, string url, string label, string icon, int order = 0, string? key = null)
    {
        if (url.Length == 0 || url == "/" || url != url.Trim('/'))
        {
            throw new InvalidOperationException($"Pagina „{label}” are adresa „{url}”: e o cale fără „/” la capete (pagina principală nu intră în meniu).");
        }
        if (key is not null && (key.Length != 1 || key[0] is < 'a' or > 'z'))
        {
            throw new InvalidOperationException($"Scurtătura paginii „{label}” e o literă mică (a–z), nu „{key}”.");
        }
        if (key == HomeKey)
        {
            throw new InvalidOperationException($"Scurtătura „{HomeKey}” e a paginii principale; „{label}” trebuie să aibă alta.");
        }

        (Area, Url, Label, Icon, Order, Key) = (area, url, label, icon, order, key);
    }

    public Area Area { get; }

    public string Url { get; }

    public string Label { get; }

    public string Icon { get; }

    public int Order { get; }

    public string? Key { get; }

    /// <summary>„G C”, sau nimic dacă pagina nu are scurtătură.</summary>
    public string Shortcut => Key is not null ? "G " + Key.ToUpper(CultureInfo.InvariantCulture) : "";
}
