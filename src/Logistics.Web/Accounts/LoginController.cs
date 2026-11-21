using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Logistics.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Accounts;

/// <summary>
/// Intrarea în cont și ieșirea. Formularul trimite emailul, parola și „Ține-mă minte”; dacă
/// ceva nu e bun, pagina se arată din nou cu erorile și cu emailul scris. După prea multe
/// parole greșite contul se blochează câteva minute (Identity), iar pentru același email de la
/// aceeași adresă sunt cel mult <see cref="LoginLimiter.AttemptsPerMinute"/> încercări pe minut.
/// Mesajul de eșec e același și pentru un email fără cont, și pentru un cont blocat: nu spune
/// cine are cont.
/// </summary>
/// <remarks>
/// Cu SSO (<see cref="SsoOptions"/>), pagina are butonul „Intră cu contul firmei”: omul trece pe
/// la furnizorul de identitate și se întoarce la <c>/login/sso/done</c>, unde
/// <see cref="SsoSignIn"/> hotărăște. Formularul cu parolă rămâne doar cu
/// <see cref="SsoOptions.PasswordLogin"/>; altfel <c>POST /login</c> nu există (404). Ieșirea
/// închide și sesiunea de la furnizor, ca pe un calculator folosit de mai mulți oameni următorul
/// să nu intre pe contul celui dinainte.
/// </remarks>
public sealed class LoginController(
    UserManager<User> users,
    SignInManager<User> signIn,
    SettingsStore settings,
    LoginLimiter limiter,
    SsoOptions sso,
    SsoSignIn ssoSignIn,
    TimeProvider clock) : Controller
{
    public const string Failed = "Nu te-am putut autentifica. Verifică emailul și parola; după 5 parole greșite, contul se blochează câteva minute.";

    /// <summary>Codul (<c>/login?error=</c>) pentru o intrare prin contul firmei care n-a mers.</summary>
    public const string SsoFailed = "failed";

    /// <summary>Ce n-a mers la intrarea prin contul firmei: codul din <c>/login?error=</c> și mesajul din pagină.</summary>
    public static IReadOnlyDictionary<string, string> SsoErrors { get; } = new Dictionary<string, string>
    {
        ["no-role"] = "Contul tău de la firmă nu are acces la Logistics. Cere-l IT-ului firmei.",
        ["taken"] = "Emailul contului tău de la firmă e deja al altui cont din Logistics. Cere-i administratorului aplicației să-l verifice.",
        ["locked"] = "Contul e blocat câteva minute, după prea multe parole greșite.",
        [SsoFailed] = "Intrarea prin contul firmei n-a mers. Încearcă din nou.",
    };

    private static readonly Dictionary<SsoOutcome, string> ErrorCodes = new()
    {
        [SsoOutcome.NoRole] = "no-role",
        [SsoOutcome.Taken] = "taken",
        [SsoOutcome.Locked] = "locked",
        [SsoOutcome.Failed] = SsoFailed,
    };

    /// <summary>Pagina de login, cu logo-ul sau numele firmei; cine e deja în cont merge la pagina principală.</summary>
    /// <param name="returnUrl">Pagina cerută înainte de login.</param>
    /// <param name="error">Ce n-a mers la intrarea prin contul firmei (<see cref="SsoErrors"/>).</param>
    /// <param name="cancellationToken">Cererea s-a anulat.</param>
    [HttpGet("login")]
    [AllowAnonymous]
    public async Task<IActionResult> ShowAsync(string? returnUrl, string? error, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect("~/");
        }
        if (sso.IsEnabled && error is not null && SsoErrors.TryGetValue(error, out var message))
        {
            ModelState.AddModelError("", message);
        }

        return await PageAsync(new LoginForm(), returnUrl, cancellationToken).ConfigureAwait(false);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> LoginAsync(LoginForm form, string? returnUrl, CancellationToken cancellationToken)
    {
        if (!sso.AllowsPassword)
        {
            return NotFound(); // doar prin contul firmei
        }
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

    /// <summary>Spre furnizorul de identitate al firmei; înapoi la <see cref="SsoDoneAsync"/>.</summary>
    [HttpPost("login/sso")]
    [AllowAnonymous]
    public IActionResult Sso(string? returnUrl)
    {
        if (!sso.IsEnabled)
        {
            return NotFound();
        }
        var properties = signIn.ConfigureExternalAuthenticationProperties(SsoOptions.Scheme, Url.Content("~/login/sso/done") + Forward(returnUrl));

        return Challenge(properties, SsoOptions.Scheme);
    }

    /// <summary>Înapoi de la furnizor: contul (<see cref="SsoSignIn"/>), apoi pagina cerută înainte de login.</summary>
    [HttpGet("login/sso/done")]
    [AllowAnonymous]
    public async Task<IActionResult> SsoDoneAsync(string? returnUrl)
    {
        if (!sso.IsEnabled)
        {
            return NotFound();
        }
        var external = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme).ConfigureAwait(false);

        var outcome = external.Succeeded && SsoIdentity.From(external.Principal, sso.RoleClaim) is { } identity
            ? await ssoSignIn.SignInAsync(identity, external.Properties.GetTokenValue("id_token")).ConfigureAwait(false)
            : SsoOutcome.Failed;
        if (outcome != SsoOutcome.SignedIn)
        {
            var query = QueryString.Create("error", ErrorCodes[outcome])
                + (Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl) : QueryString.Empty);

            return LocalRedirect(Url.Content("~/login") + query);
        }

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "~/");
    }

    /// <summary>
    /// Ieșirea: sesiunea din aplicație și, pentru una deschisă prin contul firmei (cu ID token-ul de la
    /// furnizor), și cea de la furnizor, care trimite înapoi la login. O sesiune cu parolă (în caz de
    /// urgență, când furnizorul poate să nu meargă) iese doar din aplicație.
    /// </summary>
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        var fromProvider = sso.IsEnabled && await HttpContext.GetTokenAsync("id_token").ConfigureAwait(false) is not null;
        await signIn.SignOutAsync().ConfigureAwait(false);

        return fromProvider
            ? SignOut(new AuthenticationProperties { RedirectUri = Url.Content("~/login") }, SsoOptions.Scheme)
            : LocalRedirect("~/");
    }

    private async Task<ViewResult> PageAsync(LoginForm form, string? returnUrl, CancellationToken cancellationToken)
    {
        var company = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company;
        // formularele duc mai departe pagina cerută înainte de login
        var forward = Forward(returnUrl);

        return View("~/Views/Account/Login.cshtml", new LoginPage(
            company,
            Url.Content("~/login") + forward,
            form with { Password = null },
            sso.IsEnabled ? Url.Content("~/login/sso") + forward : null,
            sso.AllowsPassword));
    }

    // ?ReturnUrl=… pentru pagina cerută înainte de login, dacă e din aplicație
    private string Forward(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl).ToString() : "";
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

/// <summary>Ce arată pagina de login: firma, unde trimit formularele și ce s-a scris (fără parolă).</summary>
/// <param name="Company">Firma (din Setări): logo-ul sau numele.</param>
/// <param name="Action">Unde trimite formularul cu parolă: <c>/login</c>, cu pagina cerută înainte (<c>ReturnUrl</c>).</param>
/// <param name="Form">Emailul și „Ține-mă minte”, după o încercare greșită.</param>
/// <param name="SsoAction">Unde trimite butonul „Intră cu contul firmei” (<c>/login/sso</c>); null fără SSO.</param>
/// <param name="PasswordLogin">Se intră și cu emailul și parola.</param>
public sealed record LoginPage(Company Company, string Action, LoginForm Form, string? SsoAction, bool PasswordLogin);
