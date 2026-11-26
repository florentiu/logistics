using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Logistics.Domain.Shared;

namespace Logistics.Domain.History;

/// <summary>
/// O acțiune din istoric: când, cine, ce și pentru ce (comanda, coletul sau ziua). Detaliile
/// se scriu în momentul acțiunii (de exemplu numărul mașinii), ca istoricul să rămână același
/// și după ce se schimbă flota sau conturile.
/// </summary>
/// <param name="At">Când, pe ora României.</param>
/// <param name="Actor">Cine.</param>
/// <param name="Action">Ce.</param>
/// <param name="Subject">Comanda, coletul sau ziua (yyyy-MM-dd).</param>
/// <param name="Details">Un obiect JSON cu valorile și textele de atunci.</param>
public sealed partial record Entry(DateTimeOffset At, Actor Actor, HistoryAction Action, string Subject, JsonElement Details)
{
    /// <summary>Ce s-a întâmplat, pe scurt, pentru oameni.</summary>
    public string Description() => Action switch
    {
        HistoryAction.PlanMove => $"{Text("from_label")} → {Text("to_label")}",
        HistoryAction.PlanMovesCleared => $"Toate mutările zilei, înapoi la propunerea automată ({Count("count", "mutare", "mutări")})",
        HistoryAction.PlanConfirmed => $"{Count("orders", "comandă", "comenzi")}, {Count("trips", "cursă", "curse")}",
        HistoryAction.LabelCorrected or HistoryAction.LabelReset => string.Join("; ", Items(Field("fields")).Select(Change)),
        HistoryAction.ShipmentsCreated => $"Din planul confirmat: {Count("count", "expediere", "expedieri")}",
        HistoryAction.ShipmentBooked => $"{Text("carrier")} · AWB {Text("awb")}",
        HistoryAction.ShipmentStatus => $"{Text("from")} → {Text("to")}" + (Text("note") != "—" ? $" · {Text("note")}" : ""),
        HistoryAction.ShipmentAnswered => $"{Text("request")} la {Text("carrier")}: {Text("answer")}",
        HistoryAction.ArrivalCheckedIn => $"{Text("supplier")} · {Text("plate")}",
        HistoryAction.ArrivalDocked => $"Rampa {Text("dock")} · {Text("plate")}",
        HistoryAction.ArrivalReceived => $"{Count("lines", "produs", "produse")} · " + (List("issues") is { Count: > 0 } issues ? string.Join("; ", issues) : "fără diferențe"),
        HistoryAction.ArrivalDeparted => Text("plate"),
        HistoryAction.ArrivalCancelled => Text("supplier"),
        HistoryAction.ArrivalResolved => Text("note"),
        HistoryAction.StockPutaway => $"{Text("name")}: {Text("quantity")} {Text("unit")} → {Text("to")}",
        HistoryAction.LocationBlocked => Text("reason"),
        HistoryAction.LocationUnblocked => $"Era blocată: {Text("reason")}",
        HistoryAction.PickDone => Count("lines", "produs cules", "produse culese") + (List("short") is { Count: > 0 } missing ? $" · lipsă: {string.Join(", ", missing)}" : ""),
        HistoryAction.PickRefilled => List("missing") is { Count: > 0 } missing ? $"Încă lipsă: {string.Join(", ", missing)}" : "Toată din stoc",
        HistoryAction.PickRouted => $"{Count("stops", "oprire", "opriri")} · " + (Field("meters") is { ValueKind: JsonValueKind.Number } meters && meters.TryGetInt32(out var m) ? $"traseu de {m} m" : "traseul ales"),
        HistoryAction.PickLoaded => Text("client"),
        HistoryAction.LoadDone => $"{Count("orders", "comandă", "comenzi")}, {Count("parcels", "colet", "colete")} · planul din {Day(Field("plan"))}",
        HistoryAction.StockRelocated => $"{Text("name")}: {Text("quantity")} {Text("unit")} {Text("from")} → {Text("to")}",
        HistoryAction.CountStarted => Count("locations", "raft", "rafturi") + (Field("blind") is { ValueKind: JsonValueKind.True } ? " · numărătoare oarbă" : ""),
        HistoryAction.CountClosed => $"{Count("locations", "raft", "rafturi")} · {Count("adjusted", "ajustare", "ajustări")}",
        HistoryAction.CountCancelled => Count("locations", "raft", "rafturi"),
        HistoryAction.ProductUpdated => $"{Text("name")}: {Text("summary")}",
        HistoryAction.ProductsImported => $"{Count("count", "fișă", "fișe")} · {Count("added", "produs nou", "produse noi")}",
        HistoryAction.LayoutPublished => $"{Count("locations", "locație", "locații")} · {Count("added", "nouă", "noi")}, {Count("removed", "scoasă", "scoase")}",
        HistoryAction.ContainerAdded => "Container urmărit",
        HistoryAction.ContainerStopped => "Nu se mai urmărește",
        HistoryAction.ContainerSourcesChanged => List("sources") is { Count: > 0 } sources ? string.Join(", ", sources) : "Nicio sursă",
        _ => throw new ArgumentOutOfRangeException(nameof(Action), Action, null),
    };

    private JsonElement Field(string name) => Field(Details, name);

    private string Text(string name) => Text(Field(name));

    /// <summary>Lista dintr-un câmp, ca texte; nimic dacă nu e o listă.</summary>
    private List<string> List(string name) => [.. Items(Field(name)).Select(Text)];

    private string Count(string name, string one, string many)
    {
        var n = Field(name) is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out var count) ? count : 0;

        return $"{n} {(n == 1 ? one : many)}";
    }

    private static string Change(JsonElement field)
    {
        var where = Text(Field(field, "level")) == "comanda" ? " (toată comanda)" : "";

        return $"{Text(Field(field, "label"))}: {Text(Field(field, "from"))} → {Text(Field(field, "to"))}{where}";
    }

    /// <summary>Câmpul cu numele dat al unui obiect; dacă lipsește, un element gol.</summary>
    private static JsonElement Field(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var field) ? field : default;

    private static List<JsonElement> Items(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array ? [.. element.EnumerateArray()] : [];

    /// <summary>Ziua planului, pentru oameni: „19.11.2026”.</summary>
    private static string Day(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && IsoDay().Match(value.GetString()!) is { Success: true } m
            ? $"{m.Groups[3].Value}.{m.Groups[2].Value}.{m.Groups[1].Value}"
            : Text(value);

    /// <summary>Un text, sau un număr („2”, „2.5”); altfel (lipsă, gol, listă) o liniuță.</summary>
    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String when value.GetString() is { Length: > 0 } text => text,
        JsonValueKind.Number => value.GetDouble().ToString(CultureInfo.InvariantCulture),
        _ => "—",
    };

    [GeneratedRegex(@"^(\d{4})-(\d{2})-(\d{2})$")]
    private static partial Regex IsoDay();
}
