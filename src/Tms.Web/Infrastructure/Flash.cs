using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Ce vede pagina după o redirecționare, o singură dată (în Laravel: <c>$errors</c> și
/// <c>old()</c>, din sesiune): erorile formularului, câmp → mesaj, și ce scrisese
/// utilizatorul (fără parole). Stau în TempData, adică într-un cookie.
/// </summary>
public static class Flash
{
    private const string ErrorsKey = "errors";
    private const string OldKey = "old";

    extension(ITempDataDictionary tempData)
    {
        public IReadOnlyDictionary<string, string> Errors
        {
            get => Read(tempData, ErrorsKey);
            set => tempData[ErrorsKey] = Write(value);
        }

        public IReadOnlyDictionary<string, string> Old
        {
            get => Read(tempData, OldKey);
            set => tempData[OldKey] = Write(value);
        }
    }

    private static string Write(IReadOnlyDictionary<string, string> values) =>
        new JsonObject(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value))).ToJsonString();

    // în ordinea în care au fost scrise (ordinea câmpurilor din formular)
    private static OrderedDictionary<string, string> Read(ITempDataDictionary tempData, string key)
    {
        var values = new OrderedDictionary<string, string>();
        if (tempData[key] is string json && Parse(json) is JsonObject stored)
        {
            foreach (var (field, value) in stored)
            {
                values[field] = value?.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : "";
            }
        }

        return values;
    }

    private static JsonNode? Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
