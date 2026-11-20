using Microsoft.AspNetCore.Authorization;

namespace Tms.Web.Accounts;

/// <summary>
/// Ce poate face fiecare rol (în Laravel: Gate-urile din <c>permissions()</c> ale modulelor).
/// Pe o rută: <c>[Authorize(Permissions.ChangeSettings)]</c>. Cine nu are voie primește 403;
/// API-ul răspunde cu JSON, ca pagina să poată arăta mesajul.
/// </summary>
public static class Permissions
{
    /// <summary>Setări, Aspect, logo: doar administratorul.</summary>
    public const string ChangeSettings = "setari.schimba";

    /// <summary>Mesajul pentru o acțiune refuzată.</summary>
    public const string AdminOnly = "Doar un administrator poate face asta.";

    internal static void Add(AuthorizationOptions options) =>
        options.AddPolicy(ChangeSettings, policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin));
}
