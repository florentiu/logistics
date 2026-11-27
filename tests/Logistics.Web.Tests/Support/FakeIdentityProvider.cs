using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Un tenant Microsoft Entra ID simulat pentru
/// intrarea prin contul firmei. Răspunde pe canalul din spate al aplicației
/// (<c>OpenIdConnectOptions.BackchannelHttpHandler</c>): documentul de descoperire, cheile
/// (JWKS) și schimbul codului pe ID token, semnat cu o cheie RSA a testului. Pagina lui de
/// login e <see cref="SignInAsync"/>: omul „se autentifică” și browserul se întoarce în aplicație.
/// </summary>
/// <param name="issuer">Emitentul (și <c>Logistics:Sso:Authority</c>) tenantului de test.</param>
public sealed class FakeIdentityProvider(string issuer = FakeIdentityProvider.DefaultIssuer) : HttpMessageHandler
{
    public const string DefaultIssuer = "https://login.microsoftonline.com/11111111-1111-4111-8111-111111111111/v2.0";

    public const string OtherIssuer = "https://login.microsoftonline.com/22222222-2222-4222-8222-222222222222/v2.0";

    public const string ClientId = "logistics-test";

    public const string ClientSecret = "secretul-aplicatiei-de-test";

    private readonly RsaSecurityKey key = new(RSA.Create(2048)) { KeyId = "cheia-de-test" };

    // codurile date browserului, până le schimbă aplicația pe token
    private readonly Dictionary<string, (string Nonce, string Challenge, Person Person)> codes = [];

    public string Issuer { get; } = issuer;

    /// <summary>Unde trimite ieșirea (<c>end_session_endpoint</c>).</summary>
    public string LogoutEndpoint => Issuer + "/logout";

    /// <summary>Ultimul ID token dat aplicației.</summary>
    public string? LastIdToken { get; private set; }

    /// <summary>
    /// Omul intră prin contul firmei: butonul din pagina de login a aplicației React
    /// (<c>POST /login/sso</c>), pagina furnizorului (aici, fără parolă) și întoarcerea în API
    /// (<c>/signin-oidc</c>, apoi <c>/login/sso/done</c>). Rezultatul e ultimul răspuns al API-ului:
    /// trimiterea înapoi în aplicație, la pagina cerută sau la login, cu eroarea.
    /// </summary>
    public async Task<HttpResponseMessage> SignInAsync(TestBrowser browser, Person person, string path = "/login/sso")
    {
        var challenge = await browser.PostAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var authorize = new Uri(challenge.RedirectsTo!);
        Assert.Equal(Issuer + "/authorize", authorize.GetLeftPart(UriPartial.Path));

        var query = QueryHelpers.ParseQuery(authorize.Query);
        Assert.Equal(ClientId, query["client_id"].ToString());
        Assert.Equal("code", query["response_type"].ToString());
        Assert.Equal("S256", query["code_challenge_method"].ToString()); // PKCE
        Assert.Equal("form_post", query["response_mode"].ToString());
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        codes[code] = (query["nonce"].ToString(), query["code_challenge"].ToString(), person);

        // furnizorul trimite browserul înapoi cu un formular (form_post), la redirect_uri
        var callback = new Uri(query["redirect_uri"].ToString());
        var back = await browser.PostAsync(callback.PathAndQuery, new Dictionary<string, string> { ["code"] = code, ["state"] = query["state"].ToString() }, fromApp: false);
        Assert.Equal(HttpStatusCode.Redirect, back.StatusCode);
        if (back.RedirectsTo!.StartsWith(TestApp.FrontendOrigin + "/login?", StringComparison.Ordinal))
        {
            return back; // refuzat la întoarcere (de pildă un cod pe care furnizorul nu l-a dat)
        }

        return await browser.GetAsync(back.RedirectsTo!);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.GetLeftPart(UriPartial.Path);
        if (url == Issuer + "/.well-known/openid-configuration")
        {
            return Json(new JsonObject
            {
                ["issuer"] = Issuer,
                ["authorization_endpoint"] = Issuer + "/authorize",
                ["token_endpoint"] = Issuer + "/token",
                ["jwks_uri"] = Issuer + "/keys",
                ["end_session_endpoint"] = LogoutEndpoint,
                ["response_types_supported"] = new JsonArray("code"),
                ["subject_types_supported"] = new JsonArray("public"),
                ["id_token_signing_alg_values_supported"] = new JsonArray("RS256"),
                ["code_challenge_methods_supported"] = new JsonArray("S256"),
            });
        }
        if (url == Issuer + "/keys")
        {
            var parameters = key.Rsa.ExportParameters(false);

            return Json(new JsonObject
            {
                ["keys"] = new JsonArray(new JsonObject
                {
                    ["kty"] = "RSA",
                    ["use"] = "sig",
                    ["alg"] = "RS256",
                    ["kid"] = key.KeyId,
                    ["n"] = Base64UrlEncoder.Encode(parameters.Modulus),
                    ["e"] = Base64UrlEncoder.Encode(parameters.Exponent),
                }),
            });
        }
        if (url == Issuer + "/token" && request.Method == HttpMethod.Post)
        {
            return Token(QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken)));
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            key.Rsa.Dispose();
        }
        base.Dispose(disposing);
    }

    // codul, o singură dată, doar pentru aplicația care l-a cerut și doar cu verificatorul PKCE
    private HttpResponseMessage Token(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> form)
    {
        var code = form["code"].ToString();
        if (form["grant_type"] != "authorization_code" || form["client_id"] != ClientId || form["client_secret"] != ClientSecret || !codes.Remove(code, out var given))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("""{"error":"invalid_grant"}""", Encoding.UTF8, "application/json") };
        }
        if (Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))) != given.Challenge)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("""{"error":"invalid_grant"}""", Encoding.UTF8, "application/json") };
        }

        var accessToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var claims = new Dictionary<string, object>
        {
            ["sub"] = given.Person.Subject,
            ["nonce"] = given.Nonce,
            ["at_hash"] = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(accessToken))[..16]),
        };
        if (given.Person.Email is { } email)
        {
            claims["email"] = email;
        }
        if (given.Person.PreferredUsername is { } username)
        {
            claims["preferred_username"] = username;
        }
        if (given.Person.Name is { } name)
        {
            claims["name"] = name;
        }
        if (given.Person.Roles.Count > 0)
        {
            claims["roles"] = given.Person.Roles.ToArray();
        }
        // tokenul pe ceasul adevărat: validarea lui (Microsoft.IdentityModel) nu folosește ceasul aplicației
        var now = DateTime.UtcNow;
        var idToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = ClientId,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });

        LastIdToken = idToken;

        return Json(new JsonObject { ["access_token"] = accessToken, ["token_type"] = "Bearer", ["expires_in"] = 300, ["id_token"] = idToken });
    }

    private static HttpResponseMessage Json(JsonObject body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
}

/// <summary>Un om din directorul firmei, cum îl descrie ID token-ul.</summary>
/// <param name="Subject">Claim-ul sub.</param>
/// <param name="Email">Claim-ul email (null: lipsește).</param>
/// <param name="Name">Claim-ul name (null: lipsește).</param>
/// <param name="Roles">Rolurile de aplicație (claim-ul roles).</param>
/// <param name="PreferredUsername">Claim-ul preferred_username (UPN-ul, la Entra ID).</param>
public sealed record Person(string Subject, string? Email, string? Name, IReadOnlyList<string> Roles, string? PreferredUsername = null);
