using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tms.Shared;

namespace Tms.Settings;

/// <summary>Firma care folosește platforma, din Setări: apare pe foi, în e-Transport și în meniu.</summary>
/// <param name="Name">Denumirea.</param>
/// <param name="Cui">CUI-ul, fără „RO”.</param>
/// <param name="Street">Strada depozitului (locul de plecare din e-Transport).</param>
/// <param name="Number">Numărul.</param>
/// <param name="PostalCode">Codul poștal.</param>
/// <param name="LogoFile">Logo-ul încărcat din Setări (pus pe dube); gol = fără logo.</param>
/// <param name="LogoVersion">Se schimbă la fiecare logo nou, ca adresa imaginii să fie alta.</param>
public sealed partial record Company(
    string Name = "",
    string Cui = "",
    string Street = "",
    string Number = "",
    string PostalCode = "",
    string LogoFile = "",
    long LogoVersion = 0)
{
    public static Company FromArray(JsonObject company) => new(
        Name: company["name"].ReadString(),
        Cui: company["cui"].ReadString(),
        Street: company["street"].ReadString(),
        Number: company["number"].ReadString(),
        PostalCode: company["postalCode"].ReadString(),
        LogoFile: company["logoFile"].ReadString(),
        LogoVersion: company["logoVersion"].ReadInt64());

    /// <summary>CUI fără „RO”: 2–10 cifre (sau 13, pentru persoane fizice).</summary>
    public static bool IsValidCui(string cui) => CuiPattern().IsMatch(cui);

    public bool HasLogo => LogoFile != "";

    /// <summary>Aceeași firmă, cu alt logo (<paramref name="file"/> gol → fără logo).</summary>
    public Company WithLogo(string file, long version) => this with { LogoFile = file, LogoVersion = version };

    public JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["cui"] = Cui,
        ["street"] = Street,
        ["number"] = Number,
        ["postalCode"] = PostalCode,
        ["logoFile"] = LogoFile,
        ["logoVersion"] = LogoVersion,
    };

    [GeneratedRegex("^([0-9]{2,10}|[0-9]{13})$")]
    private static partial Regex CuiPattern();
}
