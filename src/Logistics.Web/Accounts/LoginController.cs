using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Accounts;

/// <summary>
/// Intrarea în cont și ieșirea, doar prin contul firmei. Pagina de login a aplicației React (cu
/// <see cref="LoginApiController"/>) are un buton spre <c>/login/sso</c>: omul trece pe la furnizorul de
/// identitate (<see cref="SsoOptions"/>) și se întoarce la <c>/login/sso/done</c>, unde
/// <see cref="SsoSignIn"/> hotărăște, apoi în aplicație (<see cref="Frontend"/>), la pagina cerută
/// înainte de login (<c>ReturnUrl</c>, o cale din aplicație). Ieșirea închide și sesiunea de la
/// furnizor, ca pe un calculator folosit de mai mulți oameni următorul să nu intre pe contul celui
/// dinainte, apoi duce la login-ul aplicației.
/// </summary>
[ApiController]
public sealed class LoginController(SsoOptions sso, SsoSignIn ssoSignIn, Frontend frontend) : ControllerBase
{
    /// <summary>Codul (<c>/login?error=</c>) pentru o intrare care n-a mers.</summary>
    public const string SsoFailed = "failed";

    /// <summary>Ce n-a mers la intrare: codul din <c>/login?error=</c> și mesajul din pagina de login.</summary>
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

    /// <summary>Înapoi de la furnizor: contul (<see cref="SsoSignIn"/>), apoi pagina din aplicație cerută înainte de login, sau login-ul, cu ce n-a mers.</summary>
    [HttpGet("login/sso/done")]
    [AllowAnonymous]
    public async Task<IActionResult> SsoDoneAsync(string? returnUrl)
    {
        var external = await HttpContext.AuthenticateAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);

        var outcome = external.Succeeded && SsoIdentity.From(external.Principal, sso.RoleClaim) is { } identity
            ? await ssoSignIn.SignInAsync(HttpContext, identity, external.Properties.GetTokenValue("id_token")).ConfigureAwait(false)
            : SsoOutcome.Failed;

        return Redirect(outcome == SsoOutcome.SignedIn ? frontend.Page(returnUrl) : frontend.Login(ErrorCodes[outcome], returnUrl));
    }

    /// <summary>
    /// Ieșirea, din aplicație: sesiunea și cea de la furnizor (cu ID token-ul de la intrare, ca să
    /// nu mai întrebe ce cont), care trimite înapoi la login-ul aplicației.
    /// </summary>
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutAsync()
    {
        await HttpContext.SignOutAsync(SessionCookie.Scheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(SsoOptions.ExternalScheme).ConfigureAwait(false);

        return SignOut(new AuthenticationProperties { RedirectUri = frontend.Login() }, SsoOptions.Scheme);
    }

    // ?ReturnUrl=… pentru pagina cerută înainte de login (o cale din aplicație), dusă până la întoarcere
    private string Forward(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl).ToString() : "";
}
