using Logistics.Shared;
using Microsoft.AspNetCore.Identity;
using Npgsql;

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
    UserManager<User> users,
    SignInManager<User> signIn,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<SsoSignIn> logger)
{
    public const string ProviderDisplayName = "Contul firmei";

    // Păstrează identificatorul de eveniment folosit de loggerul generat anterior.
    private static readonly Action<ILogger, string, string, Exception?> LogTaken = LoggerMessage.Define<string, string>(
        LogLevel.Warning,
        new EventId(703255096, nameof(Taken)),
        "{Email} ({Issuer}): conflict de unicitate la salvarea contului sau a identității.");

    /// <summary>Contul pentru identitate (făcut, legat sau adus la zi) și sesiunea lui (<see cref="SessionCookie.Properties"/>).</summary>
    /// <param name="identity">Cine e omul, după furnizor.</param>
    /// <param name="idToken">ID token-ul de la furnizor, păstrat în sesiune pentru ieșire.</param>
    public async Task<SsoOutcome> SignInAsync(SsoIdentity identity, string? idToken)
    {
        if (identity.Role is not { } role)
        {
            NoRole(logger, identity.Email, identity.Issuer);

            return SsoOutcome.NoRole;
        }

        User user;
        try
        {
            user = await SaveWithRetryAsync(identity, role).ConfigureAwait(false);
        }
        catch (AccountSaveRejected rejected)
        {
            return Refused(rejected.Result, identity);
        }
        catch (PostgresException conflict) when (IsAccountConflict(conflict))
        {
            Taken(logger, identity.Email, identity.Issuer);

            return SsoOutcome.Taken;
        }

        await signIn.SignInAsync(user, SessionCookie.Properties(clock.GetUtcNow(), idToken)).ConfigureAwait(false);

        return SsoOutcome.SignedIn;
    }

    private async Task<User> SaveWithRetryAsync(SsoIdentity identity, string role)
    {
        try
        {
            return await unitOfWork.RunAsync(() => SaveAccountAsync(identity, role)).ConfigureAwait(false);
        }
        catch (Exception conflict) when (
            conflict is AccountSaveRejected rejected && IsAccountConflict(rejected.Result)
            || conflict is PostgresException postgres && IsAccountConflict(postgres))
        {
            // După rollback, recitim contul și legăturile salvate de cererea concurentă.
            return await unitOfWork.RunAsync(() => SaveAccountAsync(identity, role)).ConfigureAwait(false);
        }
    }

    private async Task<User> SaveAccountAsync(SsoIdentity identity, string role)
    {
        var user = await users.FindByLoginAsync(identity.Issuer, identity.Subject).ConfigureAwait(false);
        if (user is null)
        {
            user = new User(identity.Name, identity.Email, role);
            RequireSaved(await users.CreateAsync(user).ConfigureAwait(false));
            var login = new UserLoginInfo(identity.Issuer, identity.Subject, ProviderDisplayName);
            RequireSaved(await users.AddLoginAsync(user, login).ConfigureAwait(false));
        }
        else if (user.Name != identity.Name || user.Email != identity.Email || user.Role != role)
        {
            user.Name = identity.Name;
            user.Email = identity.Email;
            user.Role = role;
            RequireSaved(await users.UpdateAsync(user).ConfigureAwait(false));
        }

        return user;
    }

    private static void RequireSaved(IdentityResult result)
    {
        // Identity întoarce rezultatul și când store-ul a scris deja. Excepția anulează unitatea.
        if (!result.Succeeded)
        {
            throw new AccountSaveRejected(result);
        }
    }

    private SsoOutcome Refused(IdentityResult result, SsoIdentity identity)
    {
        if (IsAccountConflict(result))
        {
            Taken(logger, identity.Email, identity.Issuer);

            return SsoOutcome.Taken;
        }
        NotSaved(logger, identity.Email, string.Join(" ", result.Errors.Select(error => error.Description)));

        return SsoOutcome.Failed;
    }

    private static bool IsAccountConflict(IdentityResult result) => result.Errors.Any(error => error.Code is
        nameof(IdentityErrorDescriber.DuplicateEmail)
        or nameof(IdentityErrorDescriber.DuplicateUserName)
        or nameof(IdentityErrorDescriber.LoginAlreadyAssociated));

    private static bool IsAccountConflict(PostgresException error) =>
        error.SqlState == PostgresErrorCodes.UniqueViolation
        && error.ConstraintName is "users_normalized_email_key" or "user_logins_pkey" or "user_logins_user_id_login_provider_key";

    private sealed class AccountSaveRejected(IdentityResult result) : Exception
    {
        public IdentityResult Result { get; } = result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Email} ({Issuer}) n-are niciun rol din aplicație: nu intră.")]
    private static partial void NoRole(ILogger logger, string email, string issuer);

    private static void Taken(ILogger logger, string email, string issuer) =>
        LogTaken(logger, email, issuer, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Contul pentru {Email} nu s-a putut salva: {Errors}")]
    private static partial void NotSaved(ILogger logger, string email, string errors);
}
