using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>
/// Mesajele ASP.NET Core Identity în română, pentru ce poate ajunge la om: un email greșit sau
/// deja folosit și o parolă prea scurtă. Restul rămân cele din Identity.
/// </summary>
public sealed class RomanianIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = $"„{email}” nu e o adresă de email." };

    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = $"„{userName}” nu e o adresă de email." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = $"Există deja un cont cu emailul {email}." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = $"Există deja un cont cu emailul {userName}." };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Parola trebuie să aibă cel puțin {length} caractere." };
}
