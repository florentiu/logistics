using Logistics.Kernel;
using Microsoft.AspNetCore.Http.Extensions;

namespace Logistics.Host.Infrastructure;

/// <summary>
/// Adresa completă a unei pagini, de exemplu pentru codurile QR de pe foi: din cererea curentă
/// (schema, gazda, calea de bază, cu <see cref="UriHelper.BuildAbsolute"/>); fără cerere (în
/// consolă), din configurare (<c>Logistics:Url</c>).
/// </summary>
public sealed class AppUrls(IHttpContextAccessor http, IConfiguration configuration) : IUrlGenerator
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
