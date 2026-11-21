using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Tms.Web.Infrastructure;

namespace Tms.Web.Accounts;

/// <summary>
/// Utilizatorii din tabela users, pentru ASP.NET Core Identity: parola, emailul (care e și
/// numele de cont), amprenta de securitate și blocarea după parole greșite.
/// </summary>
public sealed class DbUserStore(Database database, TimeProvider clock) :
    IUserPasswordStore<User>,
    IUserEmailStore<User>,
    IUserSecurityStampStore<User>,
    IUserLockoutStore<User>
{
    private const string NotChangeable = "Emailul unui cont nu se schimbă.";

    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        user.Id = checked((int)await db.ValueAsync<long>(
            """
            INSERT INTO users (name, email, normalized_email, password_hash, role, security_stamp,
                               access_failed_count, lockout_end, lockout_enabled, created_at, updated_at)
            VALUES (@Name, @Email, @NormalizedEmail, @PasswordHash, @Role, @SecurityStamp,
                    @AccessFailedCount, @LockoutEnd, @LockoutEnabled, @now, @now)
            RETURNING id
            """,
            Parameters(user, now)).ConfigureAwait(false));

        return IdentityResult.Success;
    }

    /// <summary>Tot ce schimbă Identity: parola (și refăcută la intrare), amprenta, parolele greșite, blocarea.</summary>
    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            UPDATE users
            SET name = @Name, email = @Email, normalized_email = @NormalizedEmail, password_hash = @PasswordHash,
                role = @Role, security_stamp = @SecurityStamp, access_failed_count = @AccessFailedCount,
                lockout_end = @LockoutEnd, lockout_enabled = @LockoutEnabled, updated_at = @now
            WHERE id = @Id
            """,
            Parameters(user, clock.GetUtcNow())).ConfigureAwait(false);

        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("DELETE FROM users WHERE id = @id", new { id = user.Id }).ConfigureAwait(false);

        return IdentityResult.Success;
    }

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<UserRow>("SELECT * FROM users WHERE id = @id", new { id }).ConfigureAwait(false);

        return row?.ToUser();
    }

    /// <summary>Numele de cont e emailul: aceeași căutare ca <see cref="FindByEmailAsync"/>.</summary>
    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        FindByEmailAsync(normalizedUserName, cancellationToken);

    public async Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<UserRow>("SELECT * FROM users WHERE normalized_email = @normalizedEmail", new { normalizedEmail }).ConfigureAwait(false);

        return row?.ToUser();
    }

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString(CultureInfo.InvariantCulture));

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) =>
        throw new NotSupportedException(NotChangeable);

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.NormalizedEmail);

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) =>
        SetNormalizedEmailAsync(user, normalizedName, cancellationToken);

    public Task<string?> GetEmailAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task SetEmailAsync(User user, string? email, CancellationToken cancellationToken) =>
        throw new NotSupportedException(NotChangeable);

    public Task<string?> GetNormalizedEmailAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.NormalizedEmail);

    public Task SetNormalizedEmailAsync(User user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        user.NormalizedEmail = normalizedEmail ?? "";

        return Task.CompletedTask;
    }

    /// <summary>Conturile le face un administrator: emailul nu se confirmă prin mesaj.</summary>
    public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Emailul nu se confirmă prin mesaj: conturile le face un administrator.");

    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash ?? "";

        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.PasswordHash);

    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash.Length > 0);

    public Task SetSecurityStampAsync(User user, string stamp, CancellationToken cancellationToken)
    {
        user.SecurityStamp = stamp;

        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.SecurityStamp);

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnd);

    public Task SetLockoutEndDateAsync(User user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.LockoutEnd = lockoutEnd;

        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(++user.AccessFailedCount);

    public Task ResetAccessFailedCountAsync(User user, CancellationToken cancellationToken)
    {
        user.AccessFailedCount = 0;

        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.AccessFailedCount);

    public Task<bool> GetLockoutEnabledAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnabled);

    public Task SetLockoutEnabledAsync(User user, bool enabled, CancellationToken cancellationToken)
    {
        user.LockoutEnabled = enabled;

        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }

    private static object Parameters(User user, DateTimeOffset now) => new
    {
        user.Id,
        user.Name,
        user.Email,
        user.NormalizedEmail,
        user.PasswordHash,
        user.Role,
        user.SecurityStamp,
        user.AccessFailedCount,
        user.LockoutEnd,
        user.LockoutEnabled,
        now,
    };

    /// <summary>Un rând din users.</summary>
    private sealed record UserRow
    {
        public long Id { get; init; }

        public required string Name { get; init; }

        public required string Email { get; init; }

        public required string NormalizedEmail { get; init; }

        public required string PasswordHash { get; init; }

        public required string Role { get; init; }

        public required string SecurityStamp { get; init; }

        public int AccessFailedCount { get; init; }

        public DateTimeOffset? LockoutEnd { get; init; }

        public bool LockoutEnabled { get; init; }

        public User ToUser() => new()
        {
            Id = checked((int)Id),
            Name = Name,
            Email = Email,
            NormalizedEmail = NormalizedEmail,
            Role = Role,
            PasswordHash = PasswordHash,
            SecurityStamp = SecurityStamp,
            AccessFailedCount = AccessFailedCount,
            LockoutEnd = LockoutEnd,
            LockoutEnabled = LockoutEnabled,
        };
    }
}
