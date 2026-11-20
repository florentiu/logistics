using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Tests.Support;
using Tms.Web.Appearance;

namespace Tms.Web.Tests.Unit;

/// <summary>
/// Tokenurile de design: valorile implicite din CSS sunt aceleași ca tema implicită de pe
/// server, alegerile se validează, textul pe accent se citește.
/// </summary>
public sealed partial class AppearanceTest
{
    [Fact]
    public void CssDefaultsMatchTheDefaultTheme()
    {
        var css = CssToken().Matches(File.ReadAllText(Path.Combine(Repository.Root, "src", "styles", "_tokens.scss")))
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

        foreach (var (name, value) in CompanyAppearance.Tokens(CompanyAppearance.Defaults))
        {
            Assert.True(css.ContainsKey(name), $"--tms-{name} lipsește din _tokens.scss");
            Assert.True(value == css[name], $"--tms-{name} diferă între _tokens.scss ({css[name]}) și tema implicită ({value})");
        }
    }

    [Fact]
    public void EveryThemeDefinesEveryToken()
    {
        foreach (var (id, theme) in Themes.Presets)
        {
            Assert.Equal(Themes.Tokens, theme.Tokens.Keys);
            foreach (var (name, value) in theme.Tokens)
            {
                if (name != "scheme")
                {
                    Assert.True(HexColor().IsMatch(value), $"{id}.{name}: {value}");
                }
            }
        }
    }

    [Fact]
    public void ChoicesAreValidated()
    {
        var (clean, errors) = CompanyAppearance.Clean(new JsonObject { ["theme"] = "contrast", ["accent"] = "#A63D1A", ["radius"] = "rotunjite", ["font"] = "sistem", ["shell"] = "inchisa" });
        Assert.Empty(errors);
        Assert.Equal(new AppearanceChoice("contrast", "#a63d1a", "rotunjite", "sistem", "inchisa"), clean);

        Assert.Equal(["shell"], CompanyAppearance.Clean(new JsonObject { ["shell"] = "laterala" }).Errors.Keys);

        (clean, errors) = CompanyAppearance.Clean(new JsonObject { ["theme"] = "neon", ["accent"] = "red;}body{display:none", ["radius"] = "20px" });
        Assert.Equal(["theme", "radius", "accent"], errors.Keys);
        Assert.Equal(CompanyAppearance.Defaults, clean);
    }

    [Fact]
    public void AccentAndReadableText()
    {
        var light = Tokens(new JsonObject { ["accent"] = "#f2d74e" });
        Assert.Equal("#f2d74e", light["accent"]);
        Assert.Equal("#131e29", light["accent-ink"]); // pe galben: textul temei

        Assert.Equal("#ffffff", Tokens(new JsonObject { ["accent"] = "#1f5c45" })["accent-ink"]); // pe verde închis: text deschis

        var night = Tokens(new JsonObject { ["theme"] = "carbune" });
        Assert.Equal(night["surface"], night["accent-ink"]); // tema închisă: pe accentul deschis, textul închis al temei

        Assert.Equal("4px", Tokens(new JsonObject { ["radius"] = "rotunjite" })["radius"]);
    }

    [Fact]
    public void TheShellBarIsLightOrDark()
    {
        var light = Tokens(new JsonObject { ["shell"] = "deschisa", ["accent"] = "#a63d1a" });
        Assert.Equal(("#ffffff", "#131e29", "#a63d1a"), (light["shell-bg"], light["shell-ink"], light["shell-accent"])); // deschisă: suprafața și accentul temei

        var dark = Tokens(new JsonObject { ["shell"] = "inchisa", ["accent"] = "#a63d1a" });
        Assert.Equal(("#161616", "#f4f4f4", "#f4f4f4"), (dark["shell-bg"], dark["shell-ink"], dark["shell-accent"])); // închisă: gri neutru, oricare ar fi accentul

        var night = Tokens(new JsonObject { ["theme"] = "carbune", ["shell"] = "inchisa" });
        Assert.Equal((night["surface"], night["accent"]), (night["shell-bg"], night["shell-accent"])); // pe tema închisă, bara e din temă
    }

    // ca Appearance::tokens($array) din PHP: alegerile date, restul implicite
    private static IReadOnlyDictionary<string, string> Tokens(JsonObject choice) =>
        CompanyAppearance.Tokens(CompanyAppearance.Clean(choice).Choice);

    [GeneratedRegex(@"--tms-([a-z0-9-]+):\s*([^;]+);")]
    private static partial Regex CssToken();

    [GeneratedRegex("^#[0-9a-f]{6}$")]
    private static partial Regex HexColor();
}
