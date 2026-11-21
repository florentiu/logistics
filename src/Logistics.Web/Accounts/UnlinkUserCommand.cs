using Logistics.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

/// <summary>
/// <c>users unlink</c>: contul nu mai e legat de omul de la furnizorul de identitate al firmei
/// (<c>user_logins</c>). Pentru omul refăcut la furnizor (șters și făcut din nou în Entra ID:
/// alt subiect, același email), pe care <see cref="SsoSignIn"/> îl refuză („taken”): la
/// următoarea intrare contul se leagă din nou, după email, și își păstrează istoricul.
/// Sesiunile deschise ale contului se închid (amprenta de securitate se schimbă).
/// </summary>
public sealed class UnlinkUserCommand(UserManager<User> users)
{
    public async Task<int> RunAsync(string email, ITerminal terminal)
    {
        var user = await users.FindByEmailAsync(email.Trim()).ConfigureAwait(false);
        if (user is null)
        {
            await terminal.Error.WriteLineAsync($"Nu există cont cu emailul {email.Trim()}.").ConfigureAwait(false);

            return 1;
        }

        var logins = await users.GetLoginsAsync(user).ConfigureAwait(false);
        foreach (var login in logins)
        {
            var removed = await users.RemoveLoginAsync(user, login.LoginProvider, login.ProviderKey).ConfigureAwait(false);
            if (!removed.Succeeded)
            {
                await terminal.Error.WriteLineAsync(string.Join(" ", removed.Errors.Select(error => error.Description))).ConfigureAwait(false);

                return 1;
            }
        }

        await terminal.Output.WriteLineAsync(logins.Count == 0
            ? $"Contul {user.Email} nu e legat de contul firmei."
            : $"Contul {user.Email} nu mai e legat de contul firmei; la următoarea intrare se leagă din nou, după email.").ConfigureAwait(false);

        return 0;
    }
}
