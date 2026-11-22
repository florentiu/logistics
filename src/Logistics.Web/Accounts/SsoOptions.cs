using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Logistics.Web.Accounts;

/// <summary>
/// Furnizorul de identitate al firmei (OpenID Connect: Entra ID, ADFS, Okta, Keycloak), singurul
/// drum în aplicație, din configurarea instalării: <c>Logistics:Sso:Authority</c>,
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

    /// <summary>Claim-ul cu rolurile, dacă nu se dă altul: cel al rolurilor de aplicație din Entra ID.</summary>
    public const string DefaultRoleClaim = "roles";

    private SsoOptions(string authority, string clientId, string clientSecret, string roleClaim)
    {
        Authority = authority;
        ClientId = clientId;
        ClientSecret = clientSecret;
        RoleClaim = roleClaim;
    }

    /// <summary>Emitentul OpenID Connect (de unde se citește <c>.well-known/openid-configuration</c>).</summary>
    public string Authority { get; }

    public string ClientId { get; }

    public string ClientSecret { get; }

    /// <summary>Claim-ul din ID token cu rolurile din aplicație (<see cref="User.Roles"/>).</summary>
    public string RoleClaim { get; }

    /// <summary>Setările din configurare.</summary>
    /// <exception cref="InvalidOperationException">Setările lipsesc, sunt incomplete sau greșite.</exception>
    public static SsoOptions Load(IConfiguration configuration, IHostEnvironment environment)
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
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && environment.IsDevelopment()))
        {
            throw new InvalidOperationException($"{AuthoritySetting} trebuie să fie o adresă https (acum: „{authority}”).");
        }
        if (roleClaim == "")
        {
            throw new InvalidOperationException($"{RoleClaimSetting} e gol: lasă-l nesetat pentru „{DefaultRoleClaim}”.");
        }

        return new SsoOptions(authority, clientId, clientSecret, roleClaim ?? DefaultRoleClaim);
    }

    /// <summary>
    /// Handler-ul OpenID Connect: fluxul cu cod și PKCE, claim-urile cu numele din token, iar
    /// identitatea primită ajunge în cookie-ul extern al Identity, de unde o ia <see cref="SsoSignIn"/>.
    /// </summary>
    public void Configure(OpenIdConnectOptions options, IHostEnvironment environment)
    {
        options.Authority = Authority;
        options.ClientId = ClientId;
        options.ClientSecret = ClientSecret;
        options.RequireHttpsMetadata = !environment.IsDevelopment();
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.Scope.Clear();
        options.Scope.Add(OpenIdConnectScope.OpenId);
        options.Scope.Add(OpenIdConnectScope.OpenIdProfile);
        options.Scope.Add(OpenIdConnectScope.Email);
        options.SignInScheme = IdentityConstants.ExternalScheme;
        // ID token-ul ajunge în sesiune (SessionCookie.Properties): la ieșire e id_token_hint,
        // ca furnizorul să închidă sesiunea fără să mai întrebe ce cont (Entra ID) sau dacă sigur (Keycloak)
        options.SaveTokens = true;
        options.SignOutScheme = IdentityConstants.ApplicationScheme;
        options.GetClaimsFromUserInfoEndpoint = false;
        // claim-urile cu numele din token (sub, email, roles), nu cu URI-urile Microsoft
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = RoleClaim;
        // emitentul rămâne în identitate: împreună cu sub, e identitatea omului (SsoIdentity)
        options.ClaimActions.Remove("iss");
        options.SignedOutRedirectUri = "/login";
        // anulat sau refuzat la furnizor (access_denied): înapoi la login, cu mesajul
        options.Events.OnAccessDenied = context =>
        {
            SsoLog.RemoteFailure(context.HttpContext.RequestServices.GetRequiredService<ILogger<SsoOptions>>(), "access_denied", null);
            context.Response.Redirect(context.Request.PathBase + "/login?error=" + LoginController.SsoFailed);
            context.HandleResponse();

            return Task.CompletedTask;
        };
        // altă eroare de la furnizor, un token care nu trece validarea, o cerere expirată: la fel, nu pagina de eroare
        options.Events.OnRemoteFailure = context =>
        {
            SsoLog.RemoteFailure(context.HttpContext.RequestServices.GetRequiredService<ILogger<SsoOptions>>(), context.Failure?.Message ?? "", context.Failure);
            context.Response.Redirect(context.Request.PathBase + "/login?error=" + LoginController.SsoFailed);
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
