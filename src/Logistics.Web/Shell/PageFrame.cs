using Logistics.Domain.Settings;
using Logistics.Infrastructure.Accounts;
using Logistics.Web.Accounts;

namespace Logistics.Web.Shell;

/// <summary>
/// Ce arată fereastra în jurul unei pagini: bara de sus, taburile și bara de status. Se face o
/// dată pe pagină, în layout.
/// </summary>
/// <param name="Navigation">Secțiunile și paginile (<see cref="Menu"/>).</param>
/// <param name="Company">Firma din Setări.</param>
/// <param name="User">Cine e în cont.</param>
/// <param name="StatusProviders">Ce apare în bara de status (<c>Assets/status/&lt;nume&gt;.js</c>).</param>
/// <param name="Path">Adresa paginii, fără „/” la capete („” pe pagina principală).</param>
/// <param name="Title">Titlul paginii, dacă îl dă pagina.</param>
/// <param name="Version">Versiunea aplicației, din bara de status.</param>
public sealed record PageFrame(
    Navigation Navigation,
    Company Company,
    User? User,
    IReadOnlyList<string> StatusProviders,
    string Path,
    string? Title,
    string Version)
{
    /// <summary>Secțiunea paginii, sau null (pagina principală).</summary>
    public Section? Section => Navigation.SectionOf(Path);

    /// <summary>Pagina din meniu de la adresa asta, sau null.</summary>
    public MenuItem? Current => Navigation.PageAt(Path);

    public bool IsHome => Path.Length == 0;

    /// <summary>Scurtătura paginii principale, ca pe ecran („G A”).</summary>
    public static string HomeShortcut => "G " + MenuItem.HomeKey.ToUpperInvariant();
}

/// <summary>Face <see cref="PageFrame"/> pentru cererea curentă.</summary>
public sealed class PageFrames(SettingsStore settings, IConfiguration configuration)
{
    /// <summary>Versiunea din bara de status; la o instalare, <c>Logistics__Version</c>.</summary>
    public const string VersionSetting = "Logistics:Version";

    public const string DefaultVersion = "0.1";

    /// <summary>Versiunea instalării (<see cref="VersionSetting"/>; fără ea, <see cref="DefaultVersion"/>).</summary>
    public static string VersionOf(IConfiguration configuration) =>
        configuration[VersionSetting] is { Length: > 0 } version ? version : DefaultVersion;

    /// <summary>Furnizorii din bara de status: starea zilei din plan.</summary>
    private static readonly string[] StatusProviders = ["planning"];

    public async Task<PageFrame> ForAsync(HttpContext context, string? title)
    {
        return new PageFrame(
            Navigation.Default,
            (await settings.LoadAsync(context.RequestAborted).ConfigureAwait(false)).Company,
            CurrentUser.Of(context),
            StatusProviders,
            context.Request.Path.Value?.Trim('/') ?? "",
            title,
            VersionOf(configuration));
    }
}
