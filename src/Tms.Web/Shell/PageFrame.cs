using Tms.Settings;
using Tms.Web.Accounts;
using Tms.Web.Modules;

namespace Tms.Web.Shell;

/// <summary>
/// Ce arată fereastra în jurul unei pagini: bara de sus, taburile și bara de status (în Laravel:
/// datele puse de <c>View::composer</c> în <c>AppServiceProvider</c>). Se face o dată pe pagină,
/// în layout.
/// </summary>
/// <param name="Navigation">Secțiunile și paginile modulelor pornite.</param>
/// <param name="Company">Firma (din Setări): logo-ul și numele.</param>
/// <param name="User">Cine e în cont.</param>
/// <param name="Modules">Modulele pornite, pentru linkurile din JavaScript (<c>&lt;meta name="modules"&gt;</c>).</param>
/// <param name="StatusProviders">Ce pun modulele pornite în bara de status (<c>Assets/status/&lt;nume&gt;.js</c>).</param>
/// <param name="Path">Adresa paginii, fără „/” la capete („” pe pagina principală).</param>
/// <param name="Title">Titlul paginii, dacă îl dă pagina.</param>
/// <param name="Version">Versiunea aplicației, din bara de status.</param>
public sealed record PageFrame(
    Navigation Navigation,
    Company Company,
    User? User,
    IReadOnlyList<string> Modules,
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
public sealed class PageFrames(EnabledModules modules, SettingsStore settings, IConfiguration configuration)
{
    /// <summary>Versiunea din bara de status (în Laravel: <c>APP_VERSION</c>); la o instalare, <c>Tms__Version</c>.</summary>
    public const string VersionSetting = "Tms:Version";

    public const string DefaultVersion = "0.1";

    public async Task<PageFrame> ForAsync(HttpContext context, string? title)
    {
        var cancellationToken = context.RequestAborted;
        var enabled = await modules.EnabledAsync(cancellationToken).ConfigureAwait(false);

        return new PageFrame(
            await Navigation.ForAsync(modules, cancellationToken).ConfigureAwait(false),
            (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company,
            CurrentUser.Of(context),
            [.. enabled.Select(m => m.Id)],
            await modules.StatusProvidersAsync(cancellationToken).ConfigureAwait(false),
            context.Request.Path.Value?.Trim('/') ?? "",
            title,
            configuration[VersionSetting] is { Length: > 0 } version ? version : DefaultVersion);
    }
}
