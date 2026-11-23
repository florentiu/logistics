using System.Net;
using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Infrastructure.Http;

namespace Logistics.Tests.Unit;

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

        Assert.Equal((0, ""), Answer(await unreachable.SendAsync("GET", new Uri("http://osrm.test/table"))));
        Assert.Equal((0, ""), Answer(await slow.SendAsync("GET", new Uri("http://osrm.test/table"))));
        Assert.Null(new HttpResponse(200, "nu e JSON").Json());
    }

    [Fact]
    public async Task ABinaryBodyArrivesUnchanged()
    {
        byte[] pdf = [0x25, 0x50, 0x44, 0x46, 0xFF, 0xFE, 0x00, 0x80]; // „%PDF” și octeți care nu sunt UTF-8
        var transport = Transport(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(pdf) }));

        var response = await transport.SendAsync("GET", new Uri("https://api.test/label"));

        Assert.Equal(pdf, response.Content.ToArray());
    }

    private static (int Status, string Body) Answer(HttpResponse response) => (response.Status, response.Body);

    private static HttpClientTransport Transport(Func<HttpRequestMessage, Task<HttpResponseMessage>> server) =>
        new(new HttpClient(new StubHandler(server)));

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            server(request);
    }
}
