using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Settings;

namespace Tms.Web.Appearance;

/// <summary>Alegerile din pagina Aspect: tema, culoarea de accent (null: a temei), colțurile, fontul, bara de sus.</summary>
public sealed record AppearanceChoice(string Theme, string? Accent, string Radius, string Font, string Shell)
{
    public JsonObject ToJson() => new()
    {
        ["theme"] = Theme,
        ["accent"] = Accent,
        ["radius"] = Radius,
        ["font"] = Font,
        ["shell"] = Shell,
    };
}

/// <summary>
/// Aspectul aplicației, ales în pagina Aspect. Devine variabile CSS (<c>--tms-*</c>), puse de
/// server în fiecare pagină, deci se schimbă fără build. Se citește o dată pe cerere.
/// </summary>
public sealed partial class CompanyAppearance(ISettingsRepository store)
{
    /// <summary>Numele rândului din tabela settings.</summary>
    public const string Row = "appearance";

    public static AppearanceChoice Defaults { get; } = new("standard", null, "drepte", "plex", "deschisa");

    /// <summary>Bara de sus închisă pe temele deschise: gri neutru (UI Shell din @carbon/themes g100), merge cu orice accent.</summary>
    private static readonly (string Token, string Value)[] DarkShell =
    [
        ("shell-bg", "#161616"), ("shell-ink", "#f4f4f4"), ("shell-ink-2", "#c6c6c6"),
        ("shell-line", "#393939"), ("shell-hover", "#262626"), ("shell-accent", "#f4f4f4"),
    ];

    private AppearanceChoice? current;

    public async Task<AppearanceChoice> SettingsAsync(CancellationToken cancellationToken = default) =>
        current ??= Clean(await store.LoadAsync(cancellationToken).ConfigureAwait(false)).Choice;

    public async Task SaveAsync(AppearanceChoice settings, CancellationToken cancellationToken = default)
    {
        await store.SaveAsync(settings.ToJson(), cancellationToken).ConfigureAwait(false);
        current = null;
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await store.DeleteAsync(cancellationToken).ConfigureAwait(false);
        current = null;
    }

    /// <summary>
    /// Verifică alegerile din pagina Aspect: ce lipsește e implicit, ce e greșit are o eroare
    /// (câmp → mesaj) și rămâne implicit.
    /// </summary>
    public static (AppearanceChoice Choice, IReadOnlyDictionary<string, string> Errors) Clean(JsonObject input)
    {
        var errors = new OrderedDictionary<string, string>();
        string Pick<T>(string key, IReadOnlyDictionary<string, T> options, string fallback)
        {
            var value = input[key];
            if (value?.GetValueKind() == JsonValueKind.String && options.ContainsKey(value.GetValue<string>()))
            {
                return value.GetValue<string>();
            }
            if (value is not null)
            {
                errors[key] = "Alege una dintre variante.";
            }

            return fallback;
        }

        var theme = Pick("theme", Themes.Presets, Defaults.Theme);
        var radius = Pick("radius", Themes.Radii, Defaults.Radius);
        var font = Pick("font", Themes.Fonts, Defaults.Font);
        var shell = Pick("shell", Themes.Shells, Defaults.Shell);

        string? accent = null;
        var given = input["accent"];
        if (given?.GetValueKind() == JsonValueKind.String && given.GetValue<string>() is var text && Color().IsMatch(text))
        {
            accent = text.ToLowerInvariant();
        }
        else if (given is not null && !(given.GetValueKind() == JsonValueKind.String && given.GetValue<string>().Length == 0))
        {
            errors["accent"] = "Culoarea trebuie să fie de forma #1d1d1b.";
        }

        return (new AppearanceChoice(theme, accent, radius, font, shell), errors);
    }

    /// <summary>Valorile tokenurilor pentru aspectul dat (fără prefixul <c>--tms-</c>), în ordinea din CSS.</summary>
    public static IReadOnlyDictionary<string, string> Tokens(AppearanceChoice settings)
    {
        var (s, _) = Clean(settings.ToJson());
        var theme = Themes.Presets[s.Theme].Tokens;
        var tokens = new OrderedDictionary<string, string>(theme);

        if (s.Accent is not null)
        {
            tokens["accent"] = s.Accent;
        }
        tokens["accent-ink"] = ReadableOn(tokens["accent"], theme["ink"], theme["surface"]);

        tokens["radius"] = Themes.Radii[s.Radius].Value;
        tokens["font"] = Themes.Fonts[s.Font].Sans;
        tokens["font-mono"] = Themes.Fonts[s.Font].Mono;

        // bara de sus: din suprafața temei, sau închisă la alegere (pe temele închise e deja închisă)
        (string Token, string Value)[] shell = s.Shell == "inchisa" && theme["scheme"] != "dark"
            ? DarkShell
            :
            [
                ("shell-bg", theme["surface"]), ("shell-ink", theme["ink"]), ("shell-ink-2", theme["ink-2"]),
                ("shell-line", theme["line"]), ("shell-hover", theme["surface-2"]), ("shell-accent", tokens["accent"]),
            ];
        foreach (var (token, value) in shell)
        {
            tokens.TryAdd(token, value);
        }

        return tokens;
    }

    /// <summary><c>&lt;style&gt;</c> cu tokenurile aspectului salvat (are prioritate față de valorile implicite din CSS).</summary>
    public async Task<string> StyleAsync(CancellationToken cancellationToken = default)
    {
        var css = new StringBuilder();
        foreach (var (name, value) in Tokens(await SettingsAsync(cancellationToken).ConfigureAwait(false)))
        {
            css.Append(CultureInfo.InvariantCulture, $"--tms-{name}:{value};");
        }

        return $"<style id=\"tms-theme\">html:root{{{css}}}</style>";
    }

    /// <summary>„light” sau „dark”, pentru <c>&lt;html data-scheme&gt;</c>.</summary>
    public async Task<string> SchemeAsync(CancellationToken cancellationToken = default) =>
        Themes.Presets[(await SettingsAsync(cancellationToken).ConfigureAwait(false)).Theme].Scheme;

    /// <summary>
    /// Textul care se citește pe o culoare: cea mai închisă sau cea mai deschisă dintre cele
    /// două (contrastul e mai mare de partea lor peste luminanța 0,2).
    /// </summary>
    private static string ReadableOn(string hex, string a, string b)
    {
        var darker = Luminance(a) < Luminance(b) ? a : b;
        var lighter = darker == a ? b : a;

        return Luminance(hex) > 0.2 ? darker : lighter;
    }

    /// <summary>Luminanța relativă (WCAG) a unei culori #rrggbb.</summary>
    private static double Luminance(string hex)
    {
        static double Linear(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        double Channel(int at) => Linear(int.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);

        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Color();
}
