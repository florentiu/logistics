using System.Text.RegularExpressions;

namespace Logistics.Domain.Settings;

/// <summary>Firma care folosește platforma, din Setări: apare pe foi (expeditorul) și în meniu.</summary>
/// <param name="Name">Denumirea.</param>
/// <param name="Cui">CUI-ul, fără „RO”.</param>
/// <param name="Street">Strada depozitului (adresa expeditorului, pe foi).</param>
/// <param name="Number">Numărul.</param>
/// <param name="PostalCode">Codul poștal.</param>
public sealed partial record Company(
    string Name = "",
    string Cui = "",
    string Street = "",
    string Number = "",
    string PostalCode = "")
{
    /// <summary>CUI fără „RO”: 2–10 cifre (sau 13, pentru persoane fizice).</summary>
    public static bool IsValidCui(string cui) => CuiPattern().IsMatch(cui);

    [GeneratedRegex("^([0-9]{2,10}|[0-9]{13})$")]
    private static partial Regex CuiPattern();
}
