using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tms.Settings;

namespace Tms.Web.Accounts;

/// <summary>
/// Intrarea în cont și ieșirea. Formularul trimite emailul, parola și „Ține-mă minte”; dacă
/// ceva nu e bun, pagina se arată din nou cu erorile și cu emailul scris. După prea multe
/// parole greșite contul se blochează câteva minute (Identity), iar pentru același email de la
/// aceeași adresă sunt cel mult <see cref="LoginLimiter.AttemptsPerMinute"/> încercări pe minut.
/// Mesajul de eșec e același și pentru un email fără cont, și pentru un cont blocat: nu spune
/// cine are cont.
/// </summary>
public sealed class LoginController(
    UserManager<User> users,
    SignInManager<User> signIn,
    SettingsStore settings,
    LoginLimiter limiter,
    TimeProvider clock) : Controller
{
    public const string Failed = "Nu te-am putut autentifica. Verifică emailul și parola; după 5 parole greșite, contul se blochează câteva minute.";

    /// <summary>Pagina de login, cu logo-ul sau numele firmei; cine e deja în cont merge la pagina principală.</summary>
    [HttpGet("login")]
    [AllowAnonymous]
    public async Task<IActionResult> ShowAsync(string? returnUrl, CancellationToken cancellationToken) =>
        User.Identity?.IsAuthenticated == true
            ? LocalRedirect("~/")
            : await PageAsync(new LoginForm(), returnUrl, cancellationToken).ConfigureAwait(false);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> LoginAsync(LoginForm form, string? returnUrl, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect("~/"); // deja în cont
        }
        if (!ModelState.IsValid)
        {
            return await PageAsync(form, returnUrl, cancellationToken).ConfigureAwait(false);
        }

        if (limiter.Attempt(form.Email!, HttpContext.Connection.RemoteIpAddress) is { } retry)
        {
            Response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

            return StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var user = await users.FindByEmailAsync(form.Email!.Trim()).ConfigureAwait(false);
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signIn.CheckPasswordSignInAsync(user, form.Password!, lockoutOnFailure: true).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", Failed);

            return await PageAsync(form, returnUrl, cancellationToken).ConfigureAwait(false);
        }

        await signIn.SignInAsync(user!, SessionCookie.Properties(form.Remember, clock.GetUtcNow())).ConfigureAwait(false);

        // înapoi la pagina cerută înainte de login, dacă e din aplicație
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "~/");
    }

    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        await signIn.SignOutAsync().ConfigureAwait(false);

        return LocalRedirect("~/");
    }

    private async Task<ViewResult> PageAsync(LoginForm form, string? returnUrl, CancellationToken cancellationToken)
    {
        var company = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company;
        // formularul duce mai departe pagina cerută înainte de login
        var action = Url.Content("~/login") + (Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl).ToString() : "");

        return View("~/Views/Account/Login.cshtml", new LoginPage(company, action, form with { Password = null }));
    }
}

/// <summary>Ce trimite formularul de login.</summary>
public sealed record LoginForm
{
    [Required(ErrorMessage = "Scrie emailul.")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "Scrie parola.")]
    public string? Password { get; init; }

    public bool Remember { get; init; }
}

/// <summary>Ce arată pagina de login: firma, unde trimite formularul și ce s-a scris (fără parolă).</summary>
/// <param name="Company">Firma (din Setări): logo-ul sau numele.</param>
/// <param name="Action">Unde trimite formularul: <c>/login</c>, cu pagina cerută înainte (<c>ReturnUrl</c>).</param>
/// <param name="Form">Emailul și „Ține-mă minte”, după o încercare greșită.</param>
public sealed record LoginPage(Company Company, string Action, LoginForm Form);
