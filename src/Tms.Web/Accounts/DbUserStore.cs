using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Accounts;

/// <summary>
/// Utilizatorii din tabela users, pentru ASP.NET Identity. Numele de cont e emailul, cu
/// litere mici (<see cref="LowercaseNormalizer"/>), deci se caută exact, ca în Laravel.
/// </summary>
public sealed class DbUserStore(Database database, TimeProvider clock) : IUserPasswordStore<User>
{
    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        var now = DbValues.Local(clock.GetUtcNow());
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        user.Id = checked((int)await db.ValueAsync<long>(
            """
            INSERT INTO users (name, email, password, role, created_at, updated_at)
            VALUES (@name, @email, @password, @role, @now, @now)
            RETURNING id
            """,
            new { name = user.Name, email = user.Email, password = user.PasswordHash, role = user.Role, now }).ConfigureAwait(false));

        return IdentityResult.Success;
    }

    /// <summary>Numele, emailul, rolul și parola (de exemplu parola refăcută la intrare).</summary>
    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(
            "UPDATE users SET name = @name, email = @email, password = @password, role = @role, updated_at = @now WHERE id = @id",
            new { id = user.Id, name = user.Name, email = user.Email, password = user.PasswordHash, role = user.Role, now = DbValues.Local(clock.GetUtcNow()) }).ConfigureAwait(false);

        return IdentityResult.Success;
    }

    /// <summary>Doar tokenul „Ține-mă minte”: nu schimbă data ultimei modificări (ca Laravel).</summary>
    public async Task UpdateRememberTokenAsync(User user, string token, CancellationToken cancellationToken = default)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync("UPDATE users SET remember_token = @token WHERE id = @id", new { id = user.Id, token }).ConfigureAwait(false);
        user.RememberToken = token;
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
        var row = await db.RowAsync("SELECT * FROM users WHERE id = @id", new { id }).ConfigureAwait(false);

        return row is null ? null : FromRow(row);
    }

    /// <summary>După email (deja cu litere mici).</summary>
    public async Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        await using var db = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        var row = await db.RowAsync("SELECT * FROM users WHERE email = @email", new { email = normalizedUserName }).ConfigureAwait(false);

        return row is null ? null : FromRow(row);
    }

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString(CultureInfo.InvariantCulture));

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Emailul unui cont nu se schimbă.");

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);

    // emailul e deja cu litere mici: nu există o coloană separată pentru forma de căutare
    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash ?? "";

        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.PasswordHash);

    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash.Length > 0);

    public void Dispose()
    {
    }

    private static User FromRow(Row row) => new()
    {
        Id = row.GetInt32("id"),
        Name = row.GetString("name"),
        Email = row.GetString("email"),
        Role = row.GetString("role"),
        PasswordHash = row.GetString("password"),
        RememberToken = row.GetStringOrNull("remember_token"),
    };
}
