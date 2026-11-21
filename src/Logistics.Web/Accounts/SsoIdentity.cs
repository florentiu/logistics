using System.Security.Claims;

namespace Logistics.Web.Accounts;

/// <summary>
/// Cine a intrat prin contul firmei, din claim-urile ID token-ului (cu numele din token, fără
/// URI-urile Microsoft). Omul e emitentul (<c>iss</c>) și subiectul (<c>sub</c>); emailul, numele
/// și rolul se pot schimba la furnizor și se aduc la zi la fiecare intrare (<see cref="SsoSignIn"/>).
/// </summary>
/// <param name="Issuer">Emitentul: furnizorul de identitate al firmei (un tenant Entra ID, un ADFS).</param>
/// <param name="Subject">Omul, la emitentul lui; nu se schimbă.</param>
/// <param name="Email"><c>email</c> sau, dacă lipsește, <c>preferred_username</c> (UPN-ul din Entra ID, pe care îl au și cei fără căsuță de mail).</param>
/// <param name="Name"><c>name</c> sau, dacă lipsește, partea dinaintea @ a emailului.</param>
/// <param name="Role">Primul rol din <see cref="User.Roles"/> (adminul înaintea dispecerului) găsit printre rolurile din token; null: fără acces.</param>
/// <param name="EmailVerified"><c>email_verified</c>; null dacă furnizorul nu-l trimite (Entra ID, ADFS: emailul îl pune IT-ul).</param>
public sealed record SsoIdentity(string Issuer, string Subject, string Email, string Name, string? Role, bool? EmailVerified)
{
    /// <summary>Identitatea din claim-uri; null dacă lipsește emitentul, subiectul sau emailul.</summary>
    /// <param name="principal">Ce a pus handler-ul OpenID Connect în cookie-ul extern.</param>
    /// <param name="roleClaim">Claim-ul cu rolurile (<see cref="SsoOptions.RoleClaim"/>), câte unul pe rol.</param>
    public static SsoIdentity? From(ClaimsPrincipal principal, string roleClaim)
    {
        var subject = Value(principal, "sub");
        var issuer = Value(principal, "iss") ?? principal.FindFirst("sub")?.Issuer;
        var email = Value(principal, "email") ?? Value(principal, "preferred_username");
        if (subject is null || issuer is null || issuer == ClaimsIdentity.DefaultIssuer || email is null || !email.Contains('@', StringComparison.Ordinal))
        {
            return null;
        }

        var roles = principal.FindAll(roleClaim).Select(claim => claim.Value.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var role = User.Roles.Keys.FirstOrDefault(roles.Contains);
        bool? verified = Value(principal, "email_verified") is { } text && bool.TryParse(text, out var value) ? value : null;

        return new SsoIdentity(issuer, subject, email, Value(principal, "name") ?? email.Split('@')[0], role, verified);
    }

    private static string? Value(ClaimsPrincipal principal, string type) =>
        principal.FindFirst(type)?.Value.Trim() is { Length: > 0 } value ? value : null;
}
