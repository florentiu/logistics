using System.Globalization;
using Logistics.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>
/// Utilizatorii din tabela users, pentru ASP.NET Core Identity: emailul (care e și numele de
/// cont), amprenta de securitate și identitățile de la furnizorul de identitate al firmei
/// (tabela user_logins). Fără parole: se intră doar prin furnizor.
/// </summary>
public sealed class DbUserStore(Database database, TimeProvider clock) :
    IUserEmailStore<User>,
    IUserSecurityStampStore<User>,
    IUserLoginStore<User>
{
    private const string NotChangeable = "Emailul unui cont se schimbă doar la intrarea prin contul firmei, odată cu numele și rolul (SsoSignIn).";

    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        user.Id = checked((int)await db.ValueAsync<long>(
            """
            INSERT INTO users (name, email, normalized_email, role, security_stamp, created_at, updated_at)
            VALUES (@Name, @Email, @NormalizedEmail, @Role, @SecurityStamp, @now, @now)
            RETURNING id
            """,
            Parameters(user, now)).ConfigureAwait(false));

        return IdentityResult.Success;
    }

    /// <summary>Numele, emailul și rolul (de la furnizor, <see cref="SsoSignIn"/>) și amprenta de securitate.</summary>
    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            UPDATE users
            SET name = @Name, email = @Email, normalized_email = @NormalizedEmail, role = @Role,
                security_stamp = @SecurityStamp, updated_at = @now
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

    /// <summary>Emailul vine de la furnizorul de identitate: nu se confirmă prin mesaj.</summary>
    public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Emailul vine de la furnizorul de identitate: nu se confirmă prin mesaj.");

    public Task SetSecurityStampAsync(User user, string stamp, CancellationToken cancellationToken)
    {
        user.SecurityStamp = stamp;

        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.SecurityStamp);

    /// <summary>Leagă de cont o identitate (emitentul și subiectul); se scrie imediat, nu la <see cref="UpdateAsync"/>.</summary>
    public async Task AddLoginAsync(User user, UserLoginInfo login, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            """
            INSERT INTO user_logins (login_provider, provider_key, provider_display_name, user_id, created_at)
            VALUES (@LoginProvider, @ProviderKey, @ProviderDisplayName, @userId, @now)
            """,
            new { login.LoginProvider, login.ProviderKey, login.ProviderDisplayName, userId = user.Id, now = clock.GetUtcNow() }).ConfigureAwait(false);
    }

    public async Task RemoveLoginAsync(User user, string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "DELETE FROM user_logins WHERE user_id = @userId AND login_provider = @loginProvider AND provider_key = @providerKey",
            new { userId = user.Id, loginProvider, providerKey }).ConfigureAwait(false);
    }

    public async Task<IList<UserLoginInfo>> GetLoginsAsync(User user, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.QueryAsync<LoginRow>(
            "SELECT login_provider, provider_key, provider_display_name FROM user_logins WHERE user_id = @userId ORDER BY created_at, login_provider",
            new { userId = user.Id }).ConfigureAwait(false);

        return [.. rows.Select(row => new UserLoginInfo(row.LoginProvider, row.ProviderKey, row.ProviderDisplayName))];
    }

    public async Task<User?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.FirstOrDefaultAsync<UserRow>(
            """
            SELECT users.* FROM users
            JOIN user_logins ON user_logins.user_id = users.id
            WHERE user_logins.login_provider = @loginProvider AND user_logins.provider_key = @providerKey
            """,
            new { loginProvider, providerKey }).ConfigureAwait(false);

        return row?.ToUser();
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
        user.Role,
        user.SecurityStamp,
        now,
    };

    /// <summary>Un rând din user_logins.</summary>
    private sealed record LoginRow
    {
        public required string LoginProvider { get; init; }

        public required string ProviderKey { get; init; }

        public string? ProviderDisplayName { get; init; }
    }

    /// <summary>Un rând din users.</summary>
    private sealed record UserRow
    {
        public long Id { get; init; }

        public required string Name { get; init; }

        public required string Email { get; init; }

        public required string NormalizedEmail { get; init; }

        public required string Role { get; init; }

        public required string SecurityStamp { get; init; }

        public User ToUser() => new(Name, Email, Role)
        {
            Id = checked((int)Id),
            NormalizedEmail = NormalizedEmail,
            SecurityStamp = SecurityStamp,
        };
    }
}
