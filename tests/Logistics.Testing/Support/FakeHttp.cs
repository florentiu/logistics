using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Http;

namespace Logistics.Tests.Support;

/// <summary>
/// Un server HTTP simulat: răspunde după metodă și o parte din adresă, și ține minte fiecare
/// cerere (metodă, adresă, antete, corp), ca testele să verifice ce s-a trimis.
/// </summary>
public sealed class FakeHttp : IHttpTransport
{
    private readonly List<(string Method, string UrlPart, HttpResponse Response)> routes = [];

    public List<Request> Requests { get; } = [];

    /// <param name="method">GET, POST ...</param>
    /// <param name="urlPart">O bucată din adresă.</param>
    /// <param name="status">Statusul răspunsului.</param>
    /// <param name="body">Corpul: JSON (un nod) sau text.</param>
    /// <param name="contentType">Tipul corpului.</param>
    public FakeHttp On(string method, string urlPart, int status, object? body = null, string contentType = "application/json")
    {
        var text = body switch
        {
            null => "",
            JsonNode json => json.ToJsonString(),
            _ => body.ToString() ?? "",
        };
        routes.Add((method, urlPart, new HttpResponse(status, text, contentType)));

        return this;
    }

    public Task<HttpResponse> SendAsync(
        string method,
        Uri url,
        IReadOnlyDictionary<string, string>? headers = null,
        JsonNode? json = null,
        CancellationToken cancellationToken = default)
    {
        Requests.Add(new Request(method, url.ToString(), headers ?? new Dictionary<string, string>(), json?.DeepClone()));

        // ultimul pus câștigă; nimic pus pentru adresa asta: serverul „nu răspunde” (status 0)
        var route = routes.LastOrDefault(r => r.Method == method && url.ToString().Contains(r.UrlPart, StringComparison.Ordinal));

        return Task.FromResult(route.Response ?? new HttpResponse(0));
    }

    public sealed record Request(string Method, string Url, IReadOnlyDictionary<string, string> Headers, JsonNode? Json);
}
