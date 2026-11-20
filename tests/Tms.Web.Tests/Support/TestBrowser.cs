using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Tms.Web.Tests.Support;

/// <summary>
/// Un browser pentru teste: ține cookie-urile între cereri și pune în formulare tokenul CSRF,
/// ca o pagină a aplicației (<c>@csrf</c> în Laravel). Nu urmează redirecționările, ca testul
/// să le vadă.
/// </summary>
public sealed class TestBrowser(TmsApp app) : IDisposable
{
    private readonly HttpClient client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    private readonly Dictionary<string, (string Value, DateTimeOffset? Expires)> cookies = [];

    /// <summary>Cookie-ul sesiunii (autentificarea).</summary>
    public const string Session = "tms_session";

    public bool IsSignedIn => cookies.ContainsKey(Session);

    /// <summary>Emailul din cookie-ul sesiunii (cine e autentificat), sau null.</summary>
    public string? SignedInAs => Principal()?.FindFirstValue(ClaimTypes.Email);

    /// <summary>Când expiră cookie-ul sesiunii; null dacă ține cât browserul.</summary>
    public DateTimeOffset? SessionExpires => cookies.TryGetValue(Session, out var cookie) ? cookie.Expires : null;

    /// <summary>Același browser (cu cookie-urile lui), la altă instanță a aplicației.</summary>
    public TestBrowser MovedTo(TmsApp other)
    {
        var moved = new TestBrowser(other);
        foreach (var (name, cookie) in cookies)
        {
            moved.cookies[name] = cookie;
        }

        return moved;
    }

    /// <summary>O pagină cerută cu GET (cum ar deschide-o browserul).</summary>
    public async Task<HttpResponseMessage> GetAsync(string path)
    {
        Forget();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        AddCookies(request);
        var response = await client.SendAsync(request);
        Remember(response);

        return response;
    }

    /// <summary>Un formular trimis cu POST, cu tokenul CSRF al paginii (dacă <paramref name="withToken"/>).</summary>
    public async Task<HttpResponseMessage> PostAsync(string path, IDictionary<string, string>? form = null, bool withToken = true, bool fromJavaScript = false)
    {
        Forget();
        var fields = new Dictionary<string, string>(form ?? new Dictionary<string, string>());
        if (withToken)
        {
            fields["_token"] = Token();
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields) };
        if (fromJavaScript)
        {
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        }
        AddCookies(request);

        var response = await client.SendAsync(request);
        Remember(response);

        return response;
    }

    /// <summary>
    /// O cerere către API, ca din JavaScript-ul paginilor (<c>http()</c> din Assets/tms/format.js):
    /// cu tokenul CSRF în antetul X-CSRF-TOKEN și corpul JSON.
    /// </summary>
    public Task<JsonAnswer> JsonAsync(HttpMethod method, string path, JsonNode? body = null) =>
        SendAsync(method, path, body is null ? null : new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"));

    /// <summary>Ca <see cref="JsonAsync"/>, cu alt corp (de exemplu un fișier, multipart).</summary>
    public async Task<JsonAnswer> SendAsync(HttpMethod method, string path, HttpContent? content)
    {
        Forget();
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        request.Headers.Add(HeaderNames.Accept, "application/json");
        if (method != HttpMethod.Get)
        {
            request.Headers.Add("X-CSRF-TOKEN", Token());
        }
        AddCookies(request);

        using var response = await client.SendAsync(request);
        Remember(response);
        var text = await response.Content.ReadAsStringAsync();

        return new JsonAnswer(response.StatusCode, text, text.Length > 0 && response.Content.Headers.ContentType?.MediaType == "application/json" ? JsonNode.Parse(text) : null);
    }

    /// <summary>Intrarea în cont, ca din pagina de login.</summary>
    public Task<HttpResponseMessage> LoginAsync(string email, string password = TmsApp.Password, bool remember = false, string path = "/login")
    {
        var form = new Dictionary<string, string> { ["email"] = email, ["password"] = password };
        if (remember)
        {
            form["remember"] = "on";
        }

        return PostAsync(path, form);
    }

    /// <summary>Ce a pus aplicația pentru pagina următoare (erorile formularului, ce era scris).</summary>
    public ITempDataDictionary Flash()
    {
        var context = new DefaultHttpContext { RequestServices = app.Services };
        context.Request.Headers.Cookie = string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value.Value}"));

        return new TempDataDictionary(context, app.Services.GetRequiredService<ITempDataProvider>());
    }

    public void Dispose() => client.Dispose();

    // tokenul CSRF pentru cine e autentificat acum, cu cookie-ul lui (ca la încărcarea unei pagini)
    private string Token()
    {
        var context = new DefaultHttpContext { RequestServices = app.Services, User = Principal() ?? new ClaimsPrincipal(new ClaimsIdentity()) };
        var tokens = app.Services.GetRequiredService<IAntiforgery>().GetTokens(context);
        var name = app.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name!;
        cookies[name] = (tokens.CookieToken!, null);

        return tokens.RequestToken!;
    }

    private ClaimsPrincipal? Principal()
    {
        if (!cookies.TryGetValue(Session, out var session))
        {
            return null;
        }
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);

        return options.TicketDataFormat.Unprotect(Uri.UnescapeDataString(session.Value))?.Principal;
    }

    private void AddCookies(HttpRequestMessage request)
    {
        if (cookies.Count > 0)
        {
            request.Headers.Add(HeaderNames.Cookie, string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value.Value}")));
        }
    }

    // ce a expirat după ceasul aplicației nu se mai trimite, ca într-un browser
    private void Forget()
    {
        foreach (var name in cookies.Where(c => c.Value.Expires <= app.Clock.GetUtcNow()).Select(c => c.Key).ToList())
        {
            cookies.Remove(name);
        }
    }

    private void Remember(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues(HeaderNames.SetCookie, out var values))
        {
            return;
        }
        foreach (var cookie in SetCookieHeaderValue.ParseList([.. values]))
        {
            var name = cookie.Name.ToString();
            if (cookie.Expires is { } expires && expires <= app.Clock.GetUtcNow() || cookie.Value.Length == 0)
            {
                cookies.Remove(name); // șters de aplicație
            }
            else
            {
                cookies[name] = (cookie.Value.ToString(), cookie.Expires);
            }
        }
    }
}

/// <summary>Răspunsul API-ului: starea, textul și JSON-ul citit (null dacă nu e JSON).</summary>
public sealed record JsonAnswer(System.Net.HttpStatusCode Status, string Text, JsonNode? Body);

public static class Responses
{
    extension(HttpResponseMessage response)
    {
        /// <summary>Unde trimite redirecționarea: calea cu query, în aplicație; adresa întreagă, în afara ei.</summary>
        public string? RedirectsTo => response.Headers.Location is { } location
            ? location.IsAbsoluteUri && location.Host == "localhost" ? location.PathAndQuery : location.OriginalString
            : null;

        public int? RetryAfterSeconds => response.Headers.RetryAfter?.Delta is { } delta ? (int)delta.TotalSeconds : null;
    }
}
