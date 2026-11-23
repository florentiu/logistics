using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;

namespace Logistics.Infrastructure.Http;

/// <summary>
/// Cererile HTTP ale integrărilor și ale rutării, prin <see cref="HttpClient"/>. Timpii de
/// așteptare se pun pe clientul primit (în aplicație: rutarea 20 s, integrările 30 s).
/// Fără excepții: dacă serverul nu răspunde sau nu se poate ajunge la el, statusul e 0.
/// </summary>
internal sealed class HttpClientTransport(HttpClient client) : IHttpTransport
{
    public async Task<HttpResponse> SendAsync(
        string method,
        Uri url,
        IReadOnlyDictionary<string, string>? headers = null,
        JsonNode? json = null,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        foreach (var (name, value) in headers ?? new Dictionary<string, string>())
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }
        if (json is not null)
        {
            request.Content = new StringContent(json.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        }

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);

            return new HttpResponse((int)response.StatusCode, content, response.Content.Headers.ContentType?.ToString() ?? "");
        }
        catch (HttpRequestException)
        {
            return new HttpResponse(0);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new HttpResponse(0); // a expirat timpul de așteptare al clientului
        }
    }
}
