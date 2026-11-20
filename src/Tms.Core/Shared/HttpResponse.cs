using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tms.Shared;

/// <summary>Răspunsul unei cereri HTTP: statusul (0 = serverul nu a răspuns), corpul și tipul lui.</summary>
public sealed record HttpResponse(int Status, string Body = "", string ContentType = "")
{
    public bool Ok => Status is >= 200 and < 300;

    /// <summary>Corpul ca JSON, sau null dacă nu e JSON.</summary>
    public JsonNode? Json()
    {
        try
        {
            return JsonNode.Parse(Body);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
