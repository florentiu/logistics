using System.Net;
using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Tests.Unit;

/// <summary>Cererile HTTP reale: ce se trimite, ce se primește, și status 0 când serverul nu răspunde.</summary>
public sealed class HttpClientTransportTest
{
    [Fact]
    public async Task TheRequestCarriesItsHeadersAndJsonAndTheAnswerComesBack()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var transport = Transport(async request =>
        {
            sent = request;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("""{"awb": "123"}""", null, "application/json") };
        });

        var response = await transport.SendAsync(
            "POST",
            new Uri("https://api.test/shipments"),
            new Dictionary<string, string> { ["X-Api-Key"] = "cheie" },
            new JsonObject { ["parcels"] = 2 });

        Assert.Equal((HttpMethod.Post, "cheie"), (sent!.Method, sent.Headers.GetValues("X-Api-Key").Single()));
        Assert.Equal("""{"parcels":2}""", body);
        Assert.Equal((201, true, "123"), (response.Status, response.Ok, response.Json()?["awb"]?.GetValue<string>()));
        Assert.StartsWith("application/json", response.ContentType, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenTheServerCannotBeReachedTheStatusIsZero()
    {
        var unreachable = Transport(_ => throw new HttpRequestException("Connection refused"));
        var slow = Transport(_ => throw new TaskCanceledException("Timeout"));

        Assert.Equal(new HttpResponse(0), await unreachable.SendAsync("GET", new Uri("http://osrm.test/table")));
        Assert.Equal(new HttpResponse(0), await slow.SendAsync("GET", new Uri("http://osrm.test/table")));
        Assert.Null(new HttpResponse(200, "nu e JSON").Json());
    }

    private static HttpClientTransport Transport(Func<HttpRequestMessage, Task<HttpResponseMessage>> server) =>
        new(new HttpClient(new StubHandler(server)));

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            server(request);
    }
}
