using Microsoft.EntityFrameworkCore;

namespace Logistics.Infrastructure.Accounts;

/// <summary>
/// Conturile, pentru autentificare: contul din sesiune și contul unei identități de la furnizorul
/// de identitate (după emitent și subiect, în <c>user_logins</c>).
/// </summary>
public sealed class UserAccounts
{
    /// <summary>Cum apare furnizorul la conturile făcute prin el.</summary>
    public const string ProviderDisplayName = "Contul firmei";

    private readonly AccountsDbContext context;
    private readonly TimeProvider clock;

    internal UserAccounts(AccountsDbContext context, TimeProvider clock) => (this.context, this.clock) = (context, clock);

    /// <summary>Contul cu id-ul dat, doar de citit; null dacă nu mai există.</summary>
    public Task<User?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        context.Users.AsNoTracking().SingleOrDefaultAsync(account => account.Id == id, cancellationToken);

    /// <summary>
    /// Contul identității: la prima intrare se face, cu legătura lui, într-o singură tranzacție;
    /// apoi profilul se aduce la zi. Null dacă identitatea nu poate avea cont: emailul e al altui
    /// cont, sau baza a potrivit (după colaționare) identificatori care nu sunt identici.
    /// </summary>
    public Task<User?> SaveAsync(string issuer, string subject, string name, string email, string role, CancellationToken cancellationToken = default) =>
        TrySaveAsync(new Identity(issuer, subject, name, email, role), retryIfCreatedMeanwhile: true, cancellationToken);

    private async Task<User?> TrySaveAsync(Identity identity, bool retryIfCreatedMeanwhile, CancellationToken cancellationToken)
    {
        var login = await LoginsOf(identity).Include(login => login.User).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (login is not null && (login.LoginProvider != identity.Issuer || login.ProviderKey != identity.Subject))
        {
            return null; // identificatorii din token se compară exact
        }

        var user = login is null ? AddAccount(identity) : Refresh(login.User, identity);
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return user;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (login is null && retryIfCreatedMeanwhile && await LoginsOf(identity).AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                // altă cerere a făcut între timp aceeași legătură: contul e al ei, îl aducem la zi
                return await TrySaveAsync(identity, retryIfCreatedMeanwhile: false, cancellationToken).ConfigureAwait(false);
            }
            if (await EmailTakenAsync(user.NormalizedEmail, login?.UserId, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            throw;
        }
    }

    private IQueryable<AccountsDbContext.UserLogin> LoginsOf(Identity identity) =>
        context.UserLogins.Where(login => login.LoginProvider == identity.Issuer && login.ProviderKey == identity.Subject);

    private User AddAccount(Identity identity)
    {
        var now = clock.GetUtcNow();
        var user = User.Create(identity.Name, identity.Email, identity.Role, now);
        context.UserLogins.Add(new AccountsDbContext.UserLogin(identity.Issuer, identity.Subject, ProviderDisplayName, now) { User = user });

        return user;
    }

    private User Refresh(User user, Identity identity)
    {
        if (user.Name != identity.Name || user.Email != identity.Email || user.Role != identity.Role)
        {
            user.UpdateProfile(identity.Name, identity.Email, identity.Role, clock.GetUtcNow());
        }

        return user;
    }

    // emailul e al altui cont decât cel al identității (orice cont, pentru o identitate nouă)
    private Task<bool> EmailTakenAsync(string normalizedEmail, int? accountId, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(account => account.NormalizedEmail == normalizedEmail && (accountId == null || account.Id != accountId), cancellationToken);

    private sealed record Identity(string Issuer, string Subject, string Name, string Email, string Role);
}
