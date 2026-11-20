using System.Collections.ObjectModel;

namespace Tms.Web.Appearance;

/// <summary>
/// Temele predefinite: valorile tokenurilor de design (<c>--tms-*</c>). „standard” e tema
/// implicită și are aceleași valori ca <c>src/styles/_tokens.scss</c>.
/// </summary>
/// <remarks>
/// O temă nouă: o intrare în <see cref="Presets"/>, cu toate cheile din <see cref="Tokens"/>.
/// Apare singură în pagina Aspect. Valorile nu sunt alese „după ochi”: vin din design
/// system-urile publice ale aplicațiilor enterprise de depozit și ERP (tema sap_horizon /
/// sap_horizon_dark din @sap-theming/theming-base-content și temele g10 / g100 din
/// @carbon/themes), inclusiv paletele lor pentru grafice (metodele de transport și cursele).
/// </remarks>
public static class Themes
{
    /// <summary>Tokenurile pe care le definește fiecare temă, în ordine.</summary>
    public static IReadOnlyList<string> Tokens { get; } =
    [
        "scheme", "bg", "surface", "surface-2", "line", "line-strong", "ink", "ink-2", "ink-3", "accent", "danger", "warning", "success", "flota", "neplanificat", "carrier-1", "carrier-2", "carrier-3", "carrier-4", "carrier-5", "carrier-6", "stop-1", "stop-2", "stop-3", "stop-4", "stop-5", "stop-6", "stop-7", "stop-8", "stop-9", "stop-10", "on-stop",
    ];

    public static IReadOnlyDictionary<string, Theme> Presets { get; } = Ordered(new OrderedDictionary<string, Theme>
    {
        ["standard"] = new(
            "Standard",
            "Gri rece, albastru doar pe acțiuni. Ca în sistemele ERP și WMS mari.",
            Map(
            [
                ("scheme", "light"),
                ("bg", "#f5f6f7"),
                ("surface", "#ffffff"),
                ("surface-2", "#eff1f2"),
                ("line", "#e5e5e5"),
                ("line-strong", "#d9d9d9"),
                ("ink", "#131e29"),
                ("ink-2", "#556b82"),
                ("ink-3", "#758ca4"),
                ("accent", "#0070f2"),
                ("danger", "#aa0808"),
                ("warning", "#e76500"),
                ("success", "#256f3a"),
                ("flota", "#30914c"),
                ("neplanificat", "#f53232"),
                ("carrier-1", "#168eff"),
                ("carrier-2", "#c87b00"),
                ("carrier-3", "#8b47d7"),
                ("carrier-4", "#049f9a"),
                ("carrier-5", "#df1278"),
                ("carrier-6", "#75980b"),
                ("stop-1", "#168eff"),
                ("stop-2", "#c87b00"),
                ("stop-3", "#75980b"),
                ("stop-4", "#df1278"),
                ("stop-5", "#8b47d7"),
                ("stop-6", "#049f9a"),
                ("stop-7", "#0070f2"),
                ("stop-8", "#cc00dc"),
                ("stop-9", "#798c77"),
                ("stop-10", "#da6c6c"),
                ("on-stop", "#ffffff"),
            ])),
        ["contrast"] = new(
            "Contrast",
            "Gri neutru, contrast mare, albastru puternic. Pentru ecrane multe și lumină puternică.",
            Map(
            [
                ("scheme", "light"),
                ("bg", "#f4f4f4"),
                ("surface", "#ffffff"),
                ("surface-2", "#f4f4f4"),
                ("line", "#e0e0e0"),
                ("line-strong", "#c6c6c6"),
                ("ink", "#161616"),
                ("ink-2", "#525252"),
                ("ink-3", "#6f6f6f"),
                ("accent", "#0f62fe"),
                ("danger", "#da1e28"),
                ("warning", "#8e6a00"),
                ("success", "#198038"),
                ("flota", "#198038"),
                ("neplanificat", "#da1e28"),
                ("carrier-1", "#1192e8"),
                ("carrier-2", "#b28600"),
                ("carrier-3", "#6929c4"),
                ("carrier-4", "#005d5d"),
                ("carrier-5", "#9f1853"),
                ("carrier-6", "#002d9c"),
                ("stop-1", "#6929c4"),
                ("stop-2", "#1192e8"),
                ("stop-3", "#005d5d"),
                ("stop-4", "#9f1853"),
                ("stop-5", "#fa4d56"),
                ("stop-6", "#570408"),
                ("stop-7", "#198038"),
                ("stop-8", "#002d9c"),
                ("stop-9", "#ee538b"),
                ("stop-10", "#b28600"),
                ("on-stop", "#ffffff"),
            ])),
        ["seara"] = new(
            "Seară",
            "Închisă, albastru-gri. Pentru dispecerat seara.",
            Map(
            [
                ("scheme", "dark"),
                ("bg", "#12171c"),
                ("surface", "#1d232a"),
                ("surface-2", "#222b35"),
                ("line", "#2e3742"),
                ("line-strong", "#323c48"),
                ("ink", "#f5f6f7"),
                ("ink-2", "#a9b4be"),
                ("ink-3", "#8396a8"),
                ("accent", "#4db1ff"),
                ("danger", "#fa6161"),
                ("warning", "#ffdf72"),
                ("success", "#97dd40"),
                ("flota", "#30914c"),
                ("neplanificat", "#f83030"),
                ("carrier-1", "#3278be"),
                ("carrier-2", "#f2a634"),
                ("carrier-3", "#8b47d7"),
                ("carrier-4", "#049f9a"),
                ("carrier-5", "#fa4f96"),
                ("carrier-6", "#b4ce35"),
                ("stop-1", "#3278be"),
                ("stop-2", "#f2a634"),
                ("stop-3", "#b4ce35"),
                ("stop-4", "#fa4f96"),
                ("stop-5", "#8b47d7"),
                ("stop-6", "#049f9a"),
                ("stop-7", "#0070f2"),
                ("stop-8", "#f31ded"),
                ("stop-9", "#8ea18c"),
                ("stop-10", "#f28585"),
                ("on-stop", "#12171c"),
            ])),
        ["carbune"] = new(
            "Cărbune",
            "Închisă, gri neutru. Contrast mare pe ecran întunecat.",
            Map(
            [
                ("scheme", "dark"),
                ("bg", "#161616"),
                ("surface", "#262626"),
                ("surface-2", "#333333"),
                ("line", "#393939"),
                ("line-strong", "#525252"),
                ("ink", "#f4f4f4"),
                ("ink-2", "#c6c6c6"),
                ("ink-3", "#8d8d8d"),
                ("accent", "#4589ff"),
                ("danger", "#fa4d56"),
                ("warning", "#f1c21b"),
                ("success", "#42be65"),
                ("flota", "#42be65"),
                ("neplanificat", "#fa4d56"),
                ("carrier-1", "#33b1ff"),
                ("carrier-2", "#d2a106"),
                ("carrier-3", "#8a3ffc"),
                ("carrier-4", "#08bdba"),
                ("carrier-5", "#ff7eb6"),
                ("carrier-6", "#ba4e00"),
                ("stop-1", "#8a3ffc"),
                ("stop-2", "#33b1ff"),
                ("stop-3", "#007d79"),
                ("stop-4", "#ff7eb6"),
                ("stop-5", "#fa4d56"),
                ("stop-6", "#08bdba"),
                ("stop-7", "#6fdc8c"),
                ("stop-8", "#4589ff"),
                ("stop-9", "#d12771"),
                ("stop-10", "#d2a106"),
                ("on-stop", "#161616"),
            ])),
    });

    /// <summary>Colțurile: valoarea lui <c>--tms-radius</c>.</summary>
    public static IReadOnlyDictionary<string, Radius> Radii { get; } = Ordered(new OrderedDictionary<string, Radius>
    {
        ["drepte"] = new("Drepte", "0px"),
        ["discrete"] = new("Discrete", "2px"),
        ["rotunjite"] = new("Ușor rotunjite", "4px"),
    });

    public static IReadOnlyDictionary<string, Font> Fonts { get; } = Ordered(new OrderedDictionary<string, Font>
    {
        ["plex"] = new(
            "IBM Plex Sans",
            "\"IBM Plex Sans\", system-ui, -apple-system, \"Segoe UI\", Roboto, sans-serif",
            "\"IBM Plex Mono\", ui-monospace, SFMono-Regular, Menlo, monospace"),
        ["sistem"] = new(
            "Fontul sistemului",
            "system-ui, -apple-system, \"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif",
            "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace"),
    });

    /// <summary>Bara de sus (zonele, căutarea, contul).</summary>
    public static IReadOnlyDictionary<string, string> Shells { get; } = Ordered(new OrderedDictionary<string, string>
    {
        ["deschisa"] = "Deschisă",
        ["inchisa"] = "Închisă",
    });

    private static ReadOnlyDictionary<string, T> Ordered<T>(OrderedDictionary<string, T> values) => new(values);

    private static ReadOnlyDictionary<string, string> Map(IEnumerable<(string Token, string Value)> values) =>
        new(new OrderedDictionary<string, string>(values.Select(v => KeyValuePair.Create(v.Token, v.Value))));
}

/// <summary>O temă: cum se numește în pagina Aspect, pentru ce e bună și valorile ei.</summary>
/// <param name="Title">Numele din pagina Aspect.</param>
/// <param name="Note">De ce ai alege-o.</param>
/// <param name="Tokens">Token → valoare, în ordinea din <see cref="Themes.Tokens"/>.</param>
public sealed record Theme(string Title, string Note, IReadOnlyDictionary<string, string> Tokens)
{
    /// <summary>„light” sau „dark”.</summary>
    public string Scheme => Tokens["scheme"];
}

public sealed record Radius(string Title, string Value);

public sealed record Font(string Title, string Sans, string Mono);
