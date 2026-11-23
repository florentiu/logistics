using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Logistics.Domain.Shared;

/// <summary>
/// Răspunsul unei cereri HTTP: statusul (0 = serverul nu a răspuns), corpul și tipul lui.
/// Corpul e păstrat ca octeți (o etichetă PDF nu e text); <see cref="Body"/> îl dă ca text.
/// </summary>
public sealed class HttpResponse
{
    public HttpResponse(int status, byte[]? content = null, string contentType = "")
    {
        Status = status;
        Content = content ?? [];
        ContentType = contentType;
    }

    public HttpResponse(int status, string body, string contentType = "")
        : this(status, Encoding.UTF8.GetBytes(body), contentType)
    {
    }

    public int Status { get; }

    public ReadOnlyMemory<byte> Content { get; }

    public string ContentType { get; }

    /// <summary>Corpul ca text (UTF-8).</summary>
    public string Body => Encoding.UTF8.GetString(Content.Span);

    public bool Ok => Status is >= 200 and < 300;

    /// <summary>Corpul ca JSON, sau null dacă nu e JSON.</summary>
    public JsonNode? Json()
    {
        try
        {
            return JsonNode.Parse(Content.Span);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Corpul citit ca <typeparamref name="T"/> (System.Text.Json, <see cref="DocumentJson"/>); null dacă nu are forma asta.</summary>
    public T? Read<T>()
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(Content.Span, DocumentJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
