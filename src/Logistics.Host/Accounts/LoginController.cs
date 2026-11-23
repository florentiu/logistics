using Logistics.Settings.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Host.Accounts;

/// <summary>
/// Intrarea în cont și ieșirea, doar prin contul firmei. Pagina de login are un buton: omul trece
/// pe la furnizorul de identitate (<see cref="SsoOptions"/>) și se întoarce la <c>/login/sso/done</c>,
/// unde <see cref="SsoSignIn"/> hotărăște. Ieșirea închide și sesiunea de la furnizor, ca pe un
/// calculator folosit de mai mulți oameni următorul să nu intre pe contul celui dinainte.
/// </summary>
public sealed class LoginController(SettingsStore settings, SsoOptions sso, SsoSignIn ssoSignIn) : Controller
{
    /// <summary>Codul (<c>/login?error=</c>) pentru o intrare care n-a mers.</summary>
    public const string SsoFailed = "failed";

    /// <summary>Ce n-a mers la intrare: codul din <c>/login?error=</c> și mesajul din pagină.</summary>
    public static IReadOnlyDictionary<string, string> SsoErrors { get; } = new Dictionary<string, string>
    {
        ["no-role"] = "Contul tău de la firmă nu are acces la Logistics. Cere-l IT-ului firmei.",
        ["taken"] = "Emailul contului tău de la firmă e deja al altui cont din Logistics. Cere-i IT-ului firmei să verifice identitatea.",
        [SsoFailed] = "Intrarea prin contul firmei n-a mers. Încearcă din nou.",
    };

    private static readonly Dictionary<SsoOutcome, string> ErrorCodes = new()
    {
        [SsoOutcome.NoRole] = "no-role",
        [SsoOutcome.Taken] = "taken",
        [SsoOutcome.Failed] = SsoFailed,
    };

    /// <summary>Pagina de login, cu numele firmei; cine e deja în cont merge la pagina principală.</summary>
    /// <param name="returnUrl">Pagina cerută înainte de login.</param>
    /// <param name="error">Ce n-a mers la intrare (<see cref="SsoErrors"/>).</param>
    /// <param name="cancellationToken">Cererea s-a anulat.</param>
    [HttpGet("login")]
    [AllowAnonymous]
    public async Task<IActionResult> ShowAsync(string? returnUrl, string? error, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect("~/");
        }

        var companyName = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Company.Name;
        var message = error is not null && SsoErrors.TryGetValue(error, out var text) ? text : null;

        // butonul duce mai departe pagina cerută înainte de login
        return View("~/Views/Account/Login.cshtml", new LoginPage(companyName, Url.Content("~/login/sso") + Forward(returnUrl), message));
    }

    /// <summary>Spre furnizorul de identitate al firmei; înapoi la <see cref="SsoDoneAsync"/>.</summary>
    [HttpPost("login/sso")]
    [AllowAnonymous]
    public IActionResult Sso(string? returnUrl)
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Content("~/login/sso/done") + Forward(returnUrl),
        };

        return Challenge(properties, SsoOptions.Scheme);
    }

    /// <summary>Înapoi de la furnizor: contul (<see cref="SsoSignIn"/>), apoi pagina cerută înainte de login.</summary>
    [HttpGet("login/sso/done")]
    [AllowAnonymous]
    public async Task<IActionResult> SsoDoneAsync(string? returnUrl)
    {
        var external = await HttpContext.AuthenticateAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);

        var outcome = external.Succeeded && SsoIdentity.From(external.Principal, sso.RoleClaim) is { } identity
            ? await ssoSignIn.SignInAsync(HttpContext, identity, external.Properties.GetTokenValue("id_token")).ConfigureAwait(false)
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
    /// Ieșirea: sesiunea din aplicație și cea de la furnizor (cu ID token-ul de la intrare, ca să
    /// nu mai întrebe ce cont), care trimite înapoi la login.
    /// </summary>
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        await HttpContext.SignOutAsync(SessionCookie.Scheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);

        return SignOut(new AuthenticationProperties { RedirectUri = Url.Content("~/login") }, SsoOptions.Scheme);
    }

    // ?ReturnUrl=… pentru pagina cerută înainte de login, dacă e din aplicație
    private string Forward(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl).ToString() : "";
}

/// <summary>Ce arată pagina de login.</summary>
/// <param name="CompanyName">Numele firmei din Setări.</param>
/// <param name="Action">Unde trimite butonul „Intră cu contul firmei” (<c>/login/sso</c>, cu pagina cerută înainte, <c>ReturnUrl</c>).</param>
/// <param name="Error">Ce n-a mers la intrarea de dinainte (<see cref="LoginController.SsoErrors"/>), sau null.</param>
public sealed record LoginPage(string CompanyName, string Action, string? Error);
