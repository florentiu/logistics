using Logistics.Infrastructure.Accounts;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Logistics.Web.Accounts;

/// <summary>
/// Autentificarea firmei prin Microsoft Entra ID, configurată pentru un singur tenant:
/// <c>Logistics:Sso:Authority</c>,
/// <c>Logistics:Sso:ClientId</c>, <c>Logistics:Sso:ClientSecret</c> și, opțional,
/// <c>Logistics:Sso:RoleClaim</c> (sau <c>Logistics__Sso__...</c>). Cine intră și cu ce rol
/// hotărăște furnizorul (<see cref="SsoSignIn"/>). Fără ele, aplicația web nu pornește.
/// </summary>
public sealed record SsoOptions
{
    public const string AuthoritySetting = "Logistics:Sso:Authority";

    public const string ClientIdSetting = "Logistics:Sso:ClientId";

    public const string ClientSecretSetting = "Logistics:Sso:ClientSecret";

    public const string RoleClaimSetting = "Logistics:Sso:RoleClaim";

    /// <summary>Schema de autentificare a furnizorului (handler-ul OpenID Connect).</summary>
    public const string Scheme = "sso";

    internal const string ExternalScheme = "Identity.External";

    /// <summary>Claim-ul cu rolurile, dacă nu se dă altul: cel al rolurilor de aplicație din Entra ID.</summary>
    public const string DefaultRoleClaim = "roles";

    private static readonly Guid ConsumerTenant = new("9188040d-6c67-4c5b-b112-36a304b66dad");

    private SsoOptions(string authority, string clientId, string clientSecret, string roleClaim)
    {
        Authority = authority;
        ClientId = clientId;
        ClientSecret = clientSecret;
        RoleClaim = roleClaim;
    }

    /// <summary>Adresa tenantului Entra ID (de unde se citește <c>.well-known/openid-configuration</c>).</summary>
    public string Authority { get; }

    public string ClientId { get; }

    public string ClientSecret { get; }

    /// <summary>Claim-ul din ID token cu rolurile din aplicație (<see cref="User.Roles"/>).</summary>
    public string RoleClaim { get; }

    /// <summary>Setările din configurare.</summary>
    /// <exception cref="InvalidOperationException">Setările lipsesc, sunt incomplete sau greșite.</exception>
    public static SsoOptions Load(IConfiguration configuration)
    {
        var authority = configuration[AuthoritySetting]?.Trim() ?? "";
        var clientId = configuration[ClientIdSetting]?.Trim() ?? "";
        var clientSecret = configuration[ClientSecretSetting] ?? "";
        var roleClaim = configuration[RoleClaimSetting]?.Trim();

        var missing = new[] { (Name: AuthoritySetting, Value: authority), (Name: ClientIdSetting, Value: clientId), (Name: ClientSecretSetting, Value: clientSecret) }
            .Where(setting => setting.Value.Length == 0)
            .Select(setting => setting.Name)
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Se intră doar prin contul firmei, iar furnizorul de identitate nu e configurat: lipsește {string.Join(", ", missing)}. Vezi README, „Intrarea prin contul firmei”.");
        }
        if (!IsEntraAuthority(authority))
        {
            throw new InvalidOperationException($"{AuthoritySetting} trebuie să fie adresa unui tenant Microsoft Entra ID: https://login.microsoftonline.com/<tenant>/v2.0.");
        }
        if (roleClaim == "")
        {
            throw new InvalidOperationException($"{RoleClaimSetting} e gol: lasă-l nesetat pentru „{DefaultRoleClaim}”.");
        }

        return new SsoOptions(authority.TrimEnd('/'), clientId, clientSecret, roleClaim ?? DefaultRoleClaim);
    }

    private static bool IsEntraAuthority(string authority)
    {
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.IdnHost, "login.microsoftonline.com", StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
        {
            return false;
        }

        if (uri.AbsolutePath.TrimEnd('/').Split('/') is not ["", var tenant, "v2.0"])
        {
            return false;
        }

        return Guid.TryParseExact(tenant, "D", out var tenantId)
            ? tenantId != ConsumerTenant
            : tenant.Contains('.') && Uri.CheckHostName(tenant) == UriHostNameType.Dns;
    }

    /// <summary>
    /// Handler-ul OpenID Connect: fluxul cu cod și PKCE, claim-urile cu numele din token, iar
    /// identitatea primită ajunge în cookie-ul extern, de unde o ia <see cref="LoginController"/>.
    /// O intrare care n-a mers la furnizor și ieșirea se întorc la login-ul aplicației (<paramref name="frontend"/>).
    /// </summary>
    public void Configure(OpenIdConnectOptions options, Frontend frontend)
    {
        options.Authority = Authority;
        options.ClientId = ClientId;
        options.ClientSecret = ClientSecret;
        options.RequireHttpsMetadata = true;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.Scope.Clear();
        options.Scope.Add(OpenIdConnectScope.OpenId);
        options.Scope.Add(OpenIdConnectScope.OpenIdProfile);
        options.Scope.Add(OpenIdConnectScope.Email);
        options.SignInScheme = ExternalScheme;
        // ID token-ul ajunge în sesiune (SessionCookie.Properties): la ieșire e id_token_hint,
        // ca furnizorul să identifice sesiunea pe care trebuie să o închidă
        options.SaveTokens = true;
        options.SignOutScheme = SessionCookie.Scheme;
        options.GetClaimsFromUserInfoEndpoint = false;
        // claim-urile cu numele din token (sub, email, roles), nu cu URI-urile Microsoft
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = RoleClaim;
        // emitentul rămâne în identitate: împreună cu sub, e identitatea omului (SsoIdentity)
        options.ClaimActions.Remove("iss");
        options.SignedOutRedirectUri = frontend.Login();
        // anulat sau refuzat la furnizor (access_denied): înapoi la login, cu mesajul
        options.Events.OnAccessDenied = context =>
        {
            SsoLog.RemoteFailure(context.HttpContext.RequestServices.GetRequiredService<ILogger<SsoOptions>>(), "access_denied", null);
            context.Response.Redirect(frontend.Login(LoginController.SsoFailed));
            context.HandleResponse();

            return Task.CompletedTask;
        };
        // altă eroare de la furnizor, un token care nu trece validarea, o cerere expirată: la fel, nu o eroare a API-ului
        options.Events.OnRemoteFailure = context =>
        {
            SsoLog.RemoteFailure(context.HttpContext.RequestServices.GetRequiredService<ILogger<SsoOptions>>(), context.Failure?.Message ?? "", context.Failure);
            context.Response.Redirect(frontend.Login(LoginController.SsoFailed));
            context.HandleResponse();

            return Task.CompletedTask;
        };
        // ieșirea la furnizor: lângă id_token_hint și post_logout_redirect_uri, și client_id (RP-Initiated Logout 1.0)
        options.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.ClientId = ClientId;

            return Task.CompletedTask;
        };
    }

    /// <summary>Fără secret în loguri sau în excepții.</summary>
    public override string ToString() => $"SSO {Authority} ({ClientId})";
}

internal static partial class SsoLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Intrarea prin contul firmei n-a mers la furnizor: {Reason}")]
    public static partial void RemoteFailure(ILogger logger, string reason, Exception? exception);
}
