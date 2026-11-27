using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Un browser pentru teste: ține cookie-urile între cereri și pune în formulare tokenul
/// antiforgery, ca o pagină a aplicației (<c>@Html.AntiForgeryToken()</c>). Nu urmează
/// redirecționările, ca testul să le vadă.
/// </summary>
public sealed class TestBrowser(TestApp app) : IDisposable
{
    private readonly HttpClient client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    private readonly Dictionary<string, (string Value, DateTimeOffset? Expires)> cookies = [];

    private readonly AntiforgeryOptions antiforgery = app.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;

    /// <summary>Ce cere browserul când deschide o pagină sau trimite un formular.</summary>
    private const string Html = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    /// <summary>Cookie-ul sesiunii (autentificarea).</summary>
    public const string Session = Logistics.Web.Accounts.SessionCookie.Name;

    public bool IsSignedIn => cookies.ContainsKey(Session);

    /// <summary>Când expiră cookie-ul sesiunii; null dacă ține cât browserul.</summary>
    public DateTimeOffset? SessionExpires => cookies.TryGetValue(Session, out var cookie) ? cookie.Expires : null;

    /// <summary>Un cookie pus de test, de pildă o sesiune făcută altfel decât la intrare.</summary>
    public void SetCookie(string name, string value) => cookies[name] = (value, null);

    /// <summary>Același browser (cu cookie-urile lui), la altă instanță a aplicației.</summary>
    public TestBrowser MovedTo(TestApp other)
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
        request.Headers.Add(HeaderNames.Accept, Html);
        AddCookies(request);
        var response = await client.SendAsync(request);
        Remember(response);

        return response;
    }

    /// <summary>Un formular trimis cu POST, cu tokenul antiforgery al paginii (dacă <paramref name="withToken"/>).</summary>
    public async Task<HttpResponseMessage> PostAsync(string path, IDictionary<string, string>? form = null, bool withToken = true)
    {
        Forget();
        var fields = new Dictionary<string, string>(form ?? new Dictionary<string, string>());
        if (withToken)
        {
            fields[antiforgery.FormFieldName] = Token();
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Add(HeaderNames.Accept, Html);
        AddCookies(request);

        var response = await client.SendAsync(request);
        Remember(response);

        return response;
    }

    /// <summary>O citire din API care trebuie să meargă (200): corpul JSON.</summary>
    public async Task<JsonNode> GetJsonAsync(string path)
    {
        var answer = await JsonAsync(HttpMethod.Get, path);
        Assert.True(answer.Status == System.Net.HttpStatusCode.OK, $"{path}: {answer.Status} {answer.Text}");

        return answer.Body!;
    }

    /// <summary>
    /// O cerere către API, ca din JavaScript-ul paginilor (<c>http()</c> din Assets/app/format.js):
    /// cu tokenul antiforgery în antet și corpul JSON.
    /// </summary>
    public async Task<JsonAnswer> JsonAsync(HttpMethod method, string path, JsonNode? body = null)
    {
        Forget();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(HeaderNames.Accept, "application/json");
        if (method != HttpMethod.Get)
        {
            request.Headers.Add(antiforgery.HeaderName!, Token());
        }
        AddCookies(request);

        using var response = await client.SendAsync(request);
        Remember(response);
        var text = await response.Content.ReadAsStringAsync();
        var json = response.Content.Headers.ContentType?.MediaType is "application/json" or "application/problem+json";

        return new JsonAnswer(response.StatusCode, text, text.Length > 0 && json ? JsonNode.Parse(text) : null);
    }

    /// <summary>
    /// Intrarea prin contul firmei, ca omul din <see cref="TestPeople"/> cu emailul dat: butonul din
    /// pagina de login, furnizorul aplicației (<see cref="TestApp.IdentityProvider"/>) și întoarcerea.
    /// </summary>
    public Task<HttpResponseMessage> LoginAsync(string email) => app.IdentityProvider.SignInAsync(this, TestPeople.Of(email));

    public void Dispose() => client.Dispose();

    // tokenul antiforgery pentru cine e autentificat acum, cu cookie-ul lui (ca la încărcarea unei pagini)
    private string Token()
    {
        var context = new DefaultHttpContext { RequestServices = app.Services, User = Principal() ?? new ClaimsPrincipal(new ClaimsIdentity()) };
        var tokens = app.Services.GetRequiredService<IAntiforgery>().GetTokens(context);
        cookies[antiforgery.Cookie.Name!] = (tokens.CookieToken!, null);

        return tokens.RequestToken!;
    }

    // cine e în cont, cum îl vede aplicația: o sesiune expirată (cookie-ul browserului rămâne) e a nimănui
    private ClaimsPrincipal? Principal()
    {
        if (!cookies.TryGetValue(Session, out var session))
        {
            return null;
        }
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(Logistics.Web.Accounts.SessionCookie.Scheme);
        var ticket = options.TicketDataFormat.Unprotect(Uri.UnescapeDataString(session.Value));

        return ticket?.Properties.ExpiresUtc <= app.Clock.GetUtcNow() ? null : ticket?.Principal;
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
    }
}
