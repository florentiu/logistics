using System.Text.Json.Nodes;
using Logistics.Domain.Shared;

namespace Logistics.Infrastructure.Http;

/// <summary>
/// Cereri HTTP pentru integrări (transportatori, ERP): orice metodă, cu antete și corp
/// JSON. Implementarea e în aplicație; în teste, un server simulat.
/// </summary>
internal interface IHttpTransport
{
    /// <summary>Fără excepții: dacă serverul nu răspunde, răspunsul are status 0.</summary>
    /// <param name="method">GET, POST, PUT ...</param>
    /// <param name="url">Adresa completă.</param>
    /// <param name="headers">Antetele cererii.</param>
    /// <param name="json">Corpul cererii (JSON), sau null.</param>
    /// <param name="cancellationToken">Oprește cererea.</param>
    Task<HttpResponse> SendAsync(
        string method,
        Uri url,
        IReadOnlyDictionary<string, string>? headers = null,
        JsonNode? json = null,
        CancellationToken cancellationToken = default);
}
