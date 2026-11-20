namespace Tms.Web.Accounts;

/// <summary>
/// Permisiunile le definesc modulele (<see cref="Modules.Module.Permissions"/>; în Laravel:
/// Gate). Pe o rută: <c>[Authorize(PlatformModule.ChangeSettings)]</c>. Cine nu are voie
/// primește 403; API-ul răspunde cu JSON, ca pagina să poată arăta mesajul.
/// </summary>
public static class Permissions
{
    /// <summary>Mesajul pentru o acțiune refuzată (în Laravel: <c>RequirePermission</c>).</summary>
    public const string AdminOnly = "Doar un administrator poate face asta.";
}
