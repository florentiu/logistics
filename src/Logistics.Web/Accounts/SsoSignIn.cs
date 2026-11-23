using System.ComponentModel.DataAnnotations;
using Logistics.Infrastructure.Accounts;
using Microsoft.AspNetCore.Authentication;

namespace Logistics.Web.Accounts;

/// <summary>Cum s-a terminat intrarea prin contul firmei.</summary>
public enum SsoOutcome
{
    SignedIn,

    /// <summary>Furnizorul nu-i dă niciun rol din aplicație: nu intră, iar contul nu se face.</summary>
    NoRole,

    /// <summary>Conflict de unicitate la salvarea contului sau a identității.</summary>
    Taken,

    Failed,
}

/// <summary>
/// Intrarea prin contul firmei, după ce furnizorul a confirmat cine e omul (<see cref="SsoIdentity"/>).
/// Furnizorul hotărăște cine intră și cu ce rol. Logistics caută contul după emitent și subiect
/// în <c>user_logins</c> și actualizează profilul la fiecare intrare.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Fără rol din aplicație: nu intră (<see cref="SsoOutcome.NoRole"/>).</item>
/// <item>Prima intrare pentru o identitate creează contul și legătura în aceeași tranzacție.</item>
/// <item>Emailul de profil este unic. Un email folosit de alt cont oprește autentificarea.</item>
/// </list>
/// </remarks>
public sealed partial class SsoSignIn(
    UserAccounts accounts,
    TimeProvider clock,
    ILogger<SsoSignIn> logger)
{
    private static readonly EmailAddressAttribute EmailAddress = new();

    // Păstrează identificatorul de eveniment folosit de loggerul generat anterior.
    private static readonly Action<ILogger, string, string, Exception?> LogTaken = LoggerMessage.Define<string, string>(
        LogLevel.Warning,
        new EventId(703255096, nameof(Taken)),
        "{Email} ({Issuer}): conflict de unicitate la salvarea contului sau a identității.");

    /// <summary>Contul pentru identitate (făcut, legat sau adus la zi) și sesiunea lui (<see cref="SessionCookie.Properties"/>).</summary>
    /// <param name="httpContext">Cererea în care se emite cookie-ul de sesiune.</param>
    /// <param name="identity">Cine e omul, după furnizor.</param>
    /// <param name="idToken">ID token-ul de la furnizor, păstrat în sesiune pentru ieșire.</param>
    public async Task<SsoOutcome> SignInAsync(HttpContext httpContext, SsoIdentity identity, string? idToken)
    {
        if (identity.Role is not { } role)
        {
            NoRole(logger, identity.Email, identity.Issuer);

            return SsoOutcome.NoRole;
        }
        if (!EmailAddress.IsValid(identity.Email))
        {
            NotSaved(logger, identity.Email, "Adresa de email din token este invalidă.");

            return SsoOutcome.Failed;
        }

        var user = await accounts.SaveAsync(
            issuer: identity.Issuer,
            subject: identity.Subject,
            name: identity.Name,
            email: identity.Email,
            role: role,
            httpContext.RequestAborted).ConfigureAwait(false);
        if (user is null)
        {
            Taken(logger, identity.Email, identity.Issuer);

            return SsoOutcome.Taken;
        }

        var principal = UserClaims.Create(user);
        await httpContext.SignInAsync(SessionCookie.Scheme, principal, SessionCookie.Properties(clock.GetUtcNow(), idToken)).ConfigureAwait(false);
        httpContext.User = principal;

        return SsoOutcome.SignedIn;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Email} ({Issuer}) n-are niciun rol din aplicație: nu intră.")]
    private static partial void NoRole(ILogger logger, string email, string issuer);

    private static void Taken(ILogger logger, string email, string issuer) =>
        LogTaken(logger, email, issuer, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Contul pentru {Email} nu s-a putut salva: {Errors}")]
    private static partial void NotSaved(ILogger logger, string email, string errors);
}
