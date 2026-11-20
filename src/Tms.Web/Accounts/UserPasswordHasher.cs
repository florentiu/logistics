using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Tms.Web.Accounts;

/// <summary>
/// Parolele: cele noi în formatul Identity (PBKDF2). O parolă pusă de Laravel (bcrypt,
/// <c>$2y$...</c>) e recunoscută și refăcută în formatul Identity la prima intrare reușită
/// (<see cref="PasswordVerificationResult.SuccessRehashNeeded"/>: UserManager o salvează).
/// </summary>
public sealed class UserPasswordHasher(IOptions<PasswordHasherOptions>? options = null) : IPasswordHasher<User>
{
    private readonly PasswordHasher<User> identity = new(options);

    public string HashPassword(User user, string password) => identity.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
    {
        if (!IsBcrypt(hashedPassword))
        {
            return identity.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }

        return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
            ? PasswordVerificationResult.SuccessRehashNeeded
            : PasswordVerificationResult.Failed;
    }

    /// <summary>Un hash bcrypt, cum îl scrie PHP (<c>password_hash</c>, pe care îl folosește Laravel).</summary>
    public static bool IsBcrypt(string hash) =>
        hash.StartsWith("$2y$", StringComparison.Ordinal) || hash.StartsWith("$2a$", StringComparison.Ordinal) || hash.StartsWith("$2b$", StringComparison.Ordinal);
}
