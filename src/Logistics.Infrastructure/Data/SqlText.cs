namespace Logistics.Infrastructure.Data;

/// <summary>Textul căutat cu <c>LIKE</c>/<c>ILIKE</c>: caută exact ce a scris omul.</summary>
internal static class SqlText
{
    /// <summary>
    /// Modelul „conține textul”: <c>%text%</c>, cu <c>%</c>, <c>_</c> și <c>\</c> din text scăpate
    /// (caracterul de scăpare implicit al PostgreSQL e <c>\</c>), ca să nu caute orice.
    /// </summary>
    public static string Contains(string text) =>
        "%" + text.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal) + "%";
}
