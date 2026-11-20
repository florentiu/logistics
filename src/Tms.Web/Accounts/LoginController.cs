using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tms.Settings;
using Tms.Shared;
using Tms.Web.Infrastructure;

namespace Tms.Web.Accounts;

/// <summary>
/// Intrarea în cont și ieșirea (în Laravel: <c>AuthenticatedSessionController</c> din Fortify).
/// Formularul trimite emailul, parola și „Ține-mă minte”. Dacă ceva nu e bun, se întoarce la
/// login cu erorile și cu emailul scris (<see cref="Flash"/>).
/// </summary>
public sealed class LoginController(
    UserManager<User> users,
    SignInManager<User> signIn,
    DbUserStore store,
    LoginThrottle throttle,
    SettingsStore settings,
    TimeProvider clock) : Controller
{
    public const string Failed = "Nu te-am putut autentifica. Verifică emailul și parola.";

    private const string RememberChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    /// <summary>Pagina de login, cu logo-ul sau numele firmei; cine e deja în cont merge la pagina principală.</summary>
    [HttpGet("login")]
    [AllowAnonymous]
    public async Task<IActionResult> ShowAsync([FromQuery(Name = "ReturnUrl")] string? returnUrl, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(Url.Content("~/"));
        }

        var company = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company;
        // formularul duce mai departe pagina cerută înainte de login (în Laravel stătea în sesiune)
        var action = Url.Content("~/login") + (Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl).ToString() : "");

        return View("~/Views/Account/Login.cshtml", new LoginPage(company, TempData.Errors, TempData.Old, action));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> LoginAsync(
        [FromForm] string? email,
        [FromForm] string? password,
        [FromForm] string? remember,
        [FromQuery(Name = "ReturnUrl")] string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(Url.Content("~/")); // deja în cont
        }

        var address = Texts.Trim(email ?? "");
        if (throttle.Attempt(address, HttpContext.Connection.RemoteIpAddress) is { } wait)
        {
            Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);

            return StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var rememberMe = IsOn(remember);
        var errors = new OrderedDictionary<string, string>();
        if (address.Length == 0)
        {
            errors["email"] = "Completează câmpul email.";
        }
        if (Texts.Trim(password ?? "").Length == 0)
        {
            errors["password"] = "Completează câmpul parolă.";
        }

        var user = errors.Count == 0 ? await users.FindByNameAsync(address).ConfigureAwait(false) : null;
        if (errors.Count == 0 && (user is null || !await users.CheckPasswordAsync(user, password!).ConfigureAwait(false)))
        {
            errors["email"] = Failed;
        }
        if (errors.Count > 0 || user is null)
        {
            return Back(errors, address, rememberMe, returnUrl);
        }

        List<Claim> remembered = [];
        if (rememberMe)
        {
            if (string.IsNullOrEmpty(user.RememberToken))
            {
                await store.UpdateRememberTokenAsync(user, NewRememberToken()).ConfigureAwait(false);
            }
            remembered.Add(new Claim(UserClaims.RememberToken, user.RememberToken!));
        }
        await signIn.SignInWithClaimsAsync(user, SessionCookie.Properties(rememberMe, clock.GetUtcNow()), remembered).ConfigureAwait(false);

        // înapoi la pagina cerută înainte de login, dacă e din aplicație
        return Redirect(Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/"));
    }

    /// <summary>Ieșirea: și celelalte dispozitive „ținute minte” ies din cont (tokenul se schimbă).</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        if (CurrentUser.Of(HttpContext) is { RememberToken.Length: > 0 } user)
        {
            await store.UpdateRememberTokenAsync(user, NewRememberToken()).ConfigureAwait(false);
        }
        await signIn.SignOutAsync().ConfigureAwait(false);

        return Redirect(Url.Content("~/"));
    }

    private RedirectResult Back(IReadOnlyDictionary<string, string> errors, string email, bool remember, string? returnUrl)
    {
        TempData.Errors = errors;
        TempData.Old = remember ? new Dictionary<string, string> { ["email"] = email, ["remember"] = "on" } : new Dictionary<string, string> { ["email"] = email };
        var login = Url.Content("~/login");

        return Redirect(Url.IsLocalUrl(returnUrl) ? login + QueryString.Create("ReturnUrl", returnUrl) : login);
    }

    // ca boolean() din Laravel: „1”, „true”, „on”, „yes”
    private static bool IsOn(string? value) =>
        value?.Trim().ToLowerInvariant() is "1" or "true" or "on" or "yes";

    // ca Str::random(60) din Laravel
    private static string NewRememberToken() => RandomNumberGenerator.GetString(RememberChars, 60);
}

/// <summary>Ce arată pagina de login: firma și, după o încercare greșită, erorile și ce s-a scris.</summary>
/// <param name="Company">Firma (din Setări): logo-ul sau numele.</param>
/// <param name="Errors">Câmp → mesaj.</param>
/// <param name="Old">Câmp → valoarea scrisă (emailul, „Ține-mă minte”).</param>
/// <param name="Action">Unde trimite formularul: <c>/login</c>, cu pagina cerută înainte (<c>ReturnUrl</c>).</param>
public sealed record LoginPage(Company Company, IReadOnlyDictionary<string, string> Errors, IReadOnlyDictionary<string, string> Old, string Action);
