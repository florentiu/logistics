using Microsoft.AspNetCore.Http.Extensions;

namespace Logistics.Web.Http;

/// <summary>
/// Adresa completă a unei căi din API, de exemplu un webhook pe care îl cheamă un transportator: din cererea curentă
/// (schema, gazda, calea de bază, cu <see cref="UriHelper.BuildAbsolute"/>); fără cerere (în consolă), din
/// configurare (<c>Logistics:Url</c>).
/// </summary>
public sealed class ApiUrls(IHttpContextAccessor http, IConfiguration configuration)
{
    public const string Setting = "Logistics:Url";

    public Uri To(string path)
    {
        var relative = "/" + path.TrimStart('/');

        return new Uri(http.HttpContext?.Request is { } request
            ? UriHelper.BuildAbsolute(request.Scheme, request.Host, request.PathBase, relative)
            : (configuration[Setting] ?? "http://localhost").TrimEnd('/') + relative);
    }
}
