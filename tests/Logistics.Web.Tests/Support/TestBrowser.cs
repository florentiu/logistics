using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Un browser pentru teste, cu aplicația React deschisă la <see cref="TestApp.FrontendOrigin"/>: ține
/// cookie-urile API-ului între cereri și trimite, ca browserul, <c>Origin</c>-ul aplicației la
/// cererile ei către API și la formularele ei. Nu urmează redirecționările, ca testul să le vadă.
/// </summary>
public sealed class TestBrowser(TestApp app) : IDisposable
{
    private readonly HttpClient client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    private readonly Dictionary<string, (string Value, DateTimeOffset? Expires)> cookies = [];

    /// <summary>Ce cere browserul când deschide o adresă sau trimite un formular.</summary>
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

    /// <summary>O adresă a API-ului deschisă de browser cu GET (un pas din intrarea în cont, o descărcare).</summary>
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

    /// <summary>
    /// Un formular trimis cu POST: din aplicație (<paramref name="fromApp"/>), cu <c>Origin</c>-ul ei, ca
    /// ieșirea; altfel de pe altă pagină (furnizorul de identitate, alt site), cu <paramref name="origin"/> sau fără.
    /// </summary>
    public async Task<HttpResponseMessage> PostAsync(string path, IDictionary<string, string>? form = null, bool fromApp = true, string? origin = null)
    {
        Forget();
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(form ?? new Dictionary<string, string>()) };
        request.Headers.Add(HeaderNames.Accept, Html);
        AddOrigin(request, fromApp ? TestApp.FrontendOrigin : origin);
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
    /// O cerere către API, ca din aplicația React (<c>web/src/api/http.ts</c>): de pe adresa ei
    /// (<c>Origin</c>), cu cookie-ul sesiunii și corpul JSON; de pe alt site, cu <paramref name="origin"/>.
    /// </summary>
    public async Task<JsonAnswer> JsonAsync(HttpMethod method, string path, JsonNode? body = null, string origin = TestApp.FrontendOrigin)
    {
        Forget();
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(HeaderNames.Accept, "application/json");
        AddOrigin(request, origin);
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

    private static void AddOrigin(HttpRequestMessage request, string? origin)
    {
        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }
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
