using Tms.Shared;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Adresa completă a unei pagini (ca <c>url()</c> din Laravel), de exemplu pentru codurile QR de
/// pe foi: din cererea curentă (schema, gazda, calea de bază); fără cerere (în consolă), din
/// configurare (<c>Tms:Url</c>, ca <c>APP_URL</c>).
/// </summary>
public sealed class AppUrls(IHttpContextAccessor http, IConfiguration configuration) : IUrlGenerator
{
    public const string Setting = "Tms:Url";

    public Uri To(string path)
    {
        var root = http.HttpContext?.Request is { } request
            ? $"{request.Scheme}://{request.Host}{request.PathBase}"
            : configuration[Setting] ?? "http://localhost";

        return new Uri($"{root.TrimEnd('/')}/{path.TrimStart('/')}");
    }
}
