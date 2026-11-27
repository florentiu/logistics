namespace Logistics.Web.Accounts;

/// <summary>
/// Aplicația React (frontend-ul), pe adresa ei (<see cref="Setting"/>, de exemplu
/// <c>https://app.firma.ro</c>), pe același site cu API-ul (<c>https://api.firma.ro</c>), ca cookie-ul
/// sesiunii (<c>SameSite=Strict</c>) să plece și spre API. Ea citește API-ul cu sesiunea (CORS, doar pentru
/// ea), o cerere care schimbă ceva cu sesiunea cuiva vine doar de pe adresa ei (<see cref="FrontendOrigin"/>),
/// iar intrarea în cont și ieșirea se întorc la paginile ei.
/// </summary>
public sealed class Frontend
{
    /// <summary>Adresa aplicației: schema, gazda și portul, fără cale.</summary>
    public const string Setting = "Logistics:Frontend";

    private Frontend(string origin) => Origin = origin;

    /// <summary>Originea aplicației, ca în antetul <c>Origin</c> al browserului (<c>https://app.firma.ro</c>).</summary>
    public string Origin { get; }

    /// <exception cref="InvalidOperationException">Setarea lipsește sau nu e o adresă http(s) fără cale.</exception>
    public static Frontend Load(IConfiguration configuration)
    {
        if (!Uri.TryCreate(configuration[Setting], UriKind.Absolute, out var address) ||
            address.Scheme is not ("https" or "http") ||
            address.AbsolutePath != "/" || address.Query.Length > 0 || address.Fragment.Length > 0 || address.UserInfo.Length > 0)
        {
            throw new InvalidOperationException($"{Setting} trebuie să fie adresa aplicației React, fără cale: de exemplu https://app.firma.ro.");
        }

        return new Frontend(address.GetLeftPart(UriPartial.Authority));
    }

    /// <summary>O pagină a aplicației: <paramref name="path"/> (<c>/history?date=…</c>), dacă e o cale din ea; altfel prima pagină.</summary>
    public string Page(string? path) => new Uri(new Uri(Origin), IsPage(path) ? path : "/").AbsoluteUri;

    /// <summary>Pagina de login a aplicației, cu ce n-a mers la intrare (<see cref="LoginController.SsoErrors"/>) și pagina cerută înainte.</summary>
    public string Login(string? error = null, string? returnUrl = null)
    {
        var query = (error is null ? QueryString.Empty : QueryString.Create("error", error))
            + (IsPage(returnUrl) ? QueryString.Create("ReturnUrl", returnUrl) : QueryString.Empty);

        return Origin + "/login" + query;
    }

    /// <summary>Cererea vine de pe adresa aplicației: antetul <c>Origin</c>, pus de browser, nu de pagină.</summary>
    public bool Sent(HttpRequest request) => string.Equals(request.Headers.Origin, Origin, StringComparison.Ordinal);

    // o cale din aplicație („/history”), nu o adresă („//alt-site”, „https://…”)
    private static bool IsPage([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? path) =>
        path is { Length: > 0 } && path[0] == '/' && (path.Length == 1 || path[1] is not ('/' or '\\'));
}
