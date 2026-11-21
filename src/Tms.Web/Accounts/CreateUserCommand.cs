using Microsoft.AspNetCore.Identity;
using Tms.Web.Infrastructure;

namespace Tms.Web.Accounts;

/// <summary>
/// Un cont nou (<c>users create</c>, <see cref="TmsCommands"/>). Emailul se verifică întâi
/// (Identity: o adresă de email, fără alt cont cu ea), apoi parola se cere de două ori în
/// terminal și trebuie să treacă regulile Identity (<see cref="MinimumPasswordLength"/>).
/// </summary>
public sealed class CreateUserCommand(UserManager<User> users)
{
    public const int MinimumPasswordLength = 12;

    public const int MaximumNameLength = 120;

    public const string PasswordQuestion = "Parola";

    public const string RepeatQuestion = "Parola, din nou";

    public const string Mismatch = "Parolele nu sunt la fel.";

    public async Task<int> RunAsync(string email, string? name, string role, ITerminal terminal)
    {
        var typed = email.Trim();
        var user = new User { Email = typed, Name = name?.Trim() ?? typed.Split('@')[0], Role = role };
        user.NormalizedEmail = users.NormalizeEmail(typed);

        foreach (var validator in users.UserValidators)
        {
            if (await Refused(await validator.ValidateAsync(users, user).ConfigureAwait(false), terminal).ConfigureAwait(false))
            {
                return 1;
            }
        }

        var password = terminal.ReadSecret(PasswordQuestion);
        foreach (var validator in users.PasswordValidators)
        {
            if (await Refused(await validator.ValidateAsync(users, user, password).ConfigureAwait(false), terminal).ConfigureAwait(false))
            {
                return 1;
            }
        }
        if (password != terminal.ReadSecret(RepeatQuestion))
        {
            await terminal.Error.WriteLineAsync(Mismatch).ConfigureAwait(false);

            return 1;
        }

        if (await Refused(await users.CreateAsync(user, password).ConfigureAwait(false), terminal).ConfigureAwait(false))
        {
            return 1;
        }
        await terminal.Output.WriteLineAsync($"Contul {user.Email} ({user.RoleTitle}) e creat.").ConfigureAwait(false);

        return 0;
    }

    // numele de cont e emailul: „alt cont cu numele” și „alt cont cu emailul” spun același lucru
    private static async Task<bool> Refused(IdentityResult result, ITerminal terminal)
    {
        foreach (var description in result.Errors.Select(error => error.Description).Distinct())
        {
            await terminal.Error.WriteLineAsync(description).ConfigureAwait(false);
        }

        return !result.Succeeded;
    }
}
