using System.ComponentModel.DataAnnotations;
using Logistics.Infrastructure.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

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
    AccountsDbContext context,
    TimeProvider clock,
    ILogger<SsoSignIn> logger)
{
    public const string ProviderDisplayName = "Contul firmei";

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

        var user = await SaveAccountAsync(identity, role, httpContext.RequestAborted).ConfigureAwait(false);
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

    private async Task<User?> SaveAccountAsync(SsoIdentity identity, string role, CancellationToken cancellationToken)
    {
        var matchingLogins = context.UserLogins
            .Where(login => login.LoginProvider == identity.Issuer && login.ProviderKey == identity.Subject);
        for (var canRetry = true; ; canRetry = false)
        {
            var login = await matchingLogins.Include(login => login.User).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            // Identificatorii din token se compară exact, inclusiv pe baze cu o colaționare permisivă.
            if (login is not null && (login.LoginProvider != identity.Issuer || login.ProviderKey != identity.Subject))
            {
                return null;
            }

            var user = login?.User;
            if (user is null)
            {
                var now = clock.GetUtcNow();
                user = User.Create(identity.Name, identity.Email, role, now);
                context.UserLogins.Add(new AccountsDbContext.UserLogin(identity.Issuer, identity.Subject, ProviderDisplayName, now) { User = user });
            }
            else if (user.Name != identity.Name || user.Email != identity.Email || user.Role != role)
            {
                user.UpdateProfile(identity.Name, identity.Email, role, clock.GetUtcNow());
            }

            try
            {
                // O singură salvare include contul și asocierea în tranzacția EF Core.
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return user;
            }
            catch (DbUpdateException)
            {
                context.ChangeTracker.Clear();
                // După rollback, datele salvate disting un conflict de o eroare de scriere.
                if (canRetry && login is null && await matchingLogins.AnyAsync(cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                var accountId = login?.UserId;
                if (await context.Users.AnyAsync(
                    account => account.NormalizedEmail == user.NormalizedEmail && (accountId == null || account.Id != accountId),
                    cancellationToken).ConfigureAwait(false))
                {
                    return null;
                }

                throw;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Email} ({Issuer}) n-are niciun rol din aplicație: nu intră.")]
    private static partial void NoRole(ILogger logger, string email, string issuer);

    private static void Taken(ILogger logger, string email, string issuer) =>
        LogTaken(logger, email, issuer, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Contul pentru {Email} nu s-a putut salva: {Errors}")]
    private static partial void NotSaved(ILogger logger, string email, string errors);
}
