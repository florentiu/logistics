using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>Cum s-a terminat intrarea prin contul firmei.</summary>
public enum SsoOutcome
{
    SignedIn,

    /// <summary>Furnizorul nu-i dă niciun rol din aplicație: nu intră, iar contul nu se face.</summary>
    NoRole,

    /// <summary>Emailul e al altui cont, legat de altă identitate de la același furnizor (sau emailul nu e verificat).</summary>
    Taken,

    /// <summary>Contul e blocat după prea multe parole greșite (Identity).</summary>
    Locked,

    Failed,
}

/// <summary>
/// Intrarea prin contul firmei, după ce furnizorul a confirmat cine e omul (<see cref="SsoIdentity"/>).
/// Furnizorul hotărăște cine intră și cu ce rol; aplicația face contul la prima intrare și îl aduce la
/// zi la fiecare intrare.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Fără rol din aplicație: nu intră (<see cref="SsoOutcome.NoRole"/>).</item>
/// <item>Contul legat de identitate (emitent + subiect, <c>user_logins</c>): numele, emailul și rolul
/// se aduc la zi, apoi intră.</item>
/// <item>Fără legătură, dar cu un cont pe același email, fără identitate de la acest emitent (o
/// instalare trecută de la parole la SSO, o firmă mutată pe alt furnizor): se leagă, dacă
/// furnizorul nu spune că emailul e neverificat.</item>
/// <item>Altfel: cont nou, fără parolă, legat de identitate.</item>
/// </list>
/// </remarks>
public sealed partial class SsoSignIn(UserManager<User> users, SignInManager<User> signIn, TimeProvider clock, ILogger<SsoSignIn> logger)
{
    public const string ProviderDisplayName = "Contul firmei";

    /// <summary>Contul pentru identitate (făcut, legat sau adus la zi) și sesiunea lui (<see cref="SessionCookie.SsoProperties"/>).</summary>
    /// <param name="identity">Cine e omul, după furnizor.</param>
    /// <param name="idToken">ID token-ul de la furnizor, păstrat în sesiune pentru ieșire.</param>
    public async Task<SsoOutcome> SignInAsync(SsoIdentity identity, string? idToken)
    {
        if (identity.Role is not { } role)
        {
            NoRole(logger, identity.Email, identity.Issuer);

            return SsoOutcome.NoRole;
        }

        var user = await users.FindByLoginAsync(identity.Issuer, identity.Subject).ConfigureAwait(false);
        if (user is null)
        {
            var (linked, outcome) = await LinkAsync(identity, role).ConfigureAwait(false);
            if (linked is null)
            {
                return outcome;
            }
            user = linked;
        }

        if (await users.IsLockedOutAsync(user).ConfigureAwait(false))
        {
            return SsoOutcome.Locked;
        }
        if (user.Name != identity.Name || user.Email != identity.Email || user.Role != role)
        {
            user.Name = identity.Name;
            user.Email = identity.Email;
            user.Role = role;
            var updated = await users.UpdateAsync(user).ConfigureAwait(false);
            if (!updated.Succeeded)
            {
                return Refused(updated, identity);
            }
        }
        if (!await signIn.CanSignInAsync(user).ConfigureAwait(false))
        {
            return SsoOutcome.Failed;
        }

        await signIn.SignInAsync(user, SessionCookie.SsoProperties(clock.GetUtcNow(), idToken)).ConfigureAwait(false);

        return SsoOutcome.SignedIn;
    }

    // contul pentru o identitate fără legătură: cel cu același email (dacă se poate lega) sau unul nou
    private async Task<(User? User, SsoOutcome Outcome)> LinkAsync(SsoIdentity identity, string role)
    {
        var user = await users.FindByEmailAsync(identity.Email).ConfigureAwait(false);
        if (user is not null)
        {
            var logins = await users.GetLoginsAsync(user).ConfigureAwait(false);
            if (logins.Any(login => login.LoginProvider == identity.Issuer) || identity.EmailVerified == false)
            {
                Taken(logger, identity.Email, identity.Issuer, identity.EmailVerified == false);

                return (null, SsoOutcome.Taken);
            }
        }
        else
        {
            user = new User(identity.Name, identity.Email, role);
            var created = await users.CreateAsync(user).ConfigureAwait(false);
            if (!created.Succeeded)
            {
                return (null, Refused(created, identity));
            }
        }

        var linked = await users.AddLoginAsync(user, new UserLoginInfo(identity.Issuer, identity.Subject, ProviderDisplayName)).ConfigureAwait(false);

        return linked.Succeeded ? (user, SsoOutcome.SignedIn) : (null, Refused(linked, identity));
    }

    private SsoOutcome Refused(IdentityResult result, SsoIdentity identity)
    {
        var codes = result.Errors.Select(error => error.Code).ToList();
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail)) || codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            Taken(logger, identity.Email, identity.Issuer, false);

            return SsoOutcome.Taken;
        }
        NotSaved(logger, identity.Email, string.Join(" ", result.Errors.Select(error => error.Description)));

        return SsoOutcome.Failed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Email} ({Issuer}) n-are niciun rol din aplicație: nu intră.")]
    private static partial void NoRole(ILogger logger, string email, string issuer);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Email} ({Issuer}): emailul e al altui cont din aplicație, legat de altă identitate (emailul neverificat: {Unverified}).")]
    private static partial void Taken(ILogger logger, string email, string issuer, bool unverified);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Contul pentru {Email} nu s-a putut salva: {Errors}")]
    private static partial void NotSaved(ILogger logger, string email, string errors);
}
