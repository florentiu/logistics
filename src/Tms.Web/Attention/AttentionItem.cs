using System.Text.Json.Nodes;

namespace Tms.Web.Attention;

/// <summary>
/// Ce e de rezolvat într-un modul (<see cref="Modules.Module.Attention"/>), din datele lui de acum:
/// comenzi neplanificate, expedieri cu probleme, date lipsă pentru declarații. Fără nimic de
/// rezolvat, lista e goală.
/// </summary>
public interface IAttentionSource
{
    Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Un lucru de rezolvat, din datele reale ale unui modul: ce e („3 comenzi neplanificate”), de
/// ce contează sau ce urmează, cât de urgent e și pagina unde se rezolvă (relativ la aplicație,
/// „planning”). Cheia („planning.unplanned”) rămâne aceeași de la o citire la alta.
/// </summary>
/// <remarks>În Laravel: <c>App\Attention\Attention</c> (clasa nu poate purta numele namespace-ului).</remarks>
public sealed record AttentionItem(string Key, Severity Severity, string Title, string Detail, string Url)
{
    public JsonObject ToJson() => new()
    {
        ["key"] = Key,
        ["severity"] = Severity.Value,
        ["severityTitle"] = Severity.Title,
        ["title"] = Title,
        ["detail"] = Detail,
        ["url"] = Url,
    };
}

/// <summary>Cât de urgent e un lucru de rezolvat (în ordinea din listă: cele critice întâi).</summary>
public enum Severity
{
    /// <summary>Blochează ziua sau un client așteaptă: acum.</summary>
    Critical,

    /// <summary>Trebuie rezolvat azi.</summary>
    Warning,

    /// <summary>De urmărit.</summary>
    Info,
}

public static class SeverityExtensions
{
    extension(Severity severity)
    {
        public string Value => severity switch
        {
            Severity.Critical => "critical",
            Severity.Warning => "warning",
            Severity.Info => "info",
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
        };

        public string Title => severity switch
        {
            Severity.Critical => "Critic",
            Severity.Warning => "Atenție",
            Severity.Info => "De urmărit",
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
        };
    }
}
