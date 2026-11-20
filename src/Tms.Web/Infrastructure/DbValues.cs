using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tms.Shared;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Valorile cum le ține baza, la fel ca în Laravel. Orele sunt ora României, fără fus, la
/// secundă (<c>timestamp(0)</c>, scrise de PHP cu <c>Y-m-d H:i:s</c>). Zilele planului sunt
/// text <c>yyyy-MM-dd</c>.
/// </summary>
internal static class DbValues
{
    private static readonly JsonSerializerOptions Unescaped = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Ora pentru bază: ora României, fără fracțiuni de secundă (PHP le tăia; baza le-ar rotunji).</summary>
    public static DateTime Local(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, RomanianClock.TimeZone).DateTime;

        return DateTime.SpecifyKind(local.AddTicks(-(local.Ticks % TimeSpan.TicksPerSecond)), DateTimeKind.Unspecified);
    }

    public static DateTime? Local(DateTimeOffset? at) => at is { } time ? Local(time) : null;

    /// <summary>O oră locală primită de nucleu (comenzile), trimisă ca oră fără fus.</summary>
    public static DateTime Local(DateTime local) => DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

    /// <summary>Începutul și sfârșitul zilei (00:00:00 și 23:59:59), ca în PHP.</summary>
    public static (DateTime Start, DateTime End) WholeDay(DateOnly day) =>
        (day.ToDateTime(TimeOnly.MinValue), day.ToDateTime(new TimeOnly(23, 59, 59)));

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateOnly ParseDay(string text) => DateOnly.ParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>JSON cu diacriticele scrise ca atare (în PHP: <c>JSON_UNESCAPED_UNICODE</c>).</summary>
    public static string Json(JsonNode node) => node.ToJsonString(Unescaped);

    /// <inheritdoc cref="Json(JsonNode)"/>
    public static string Json(JsonElement element) => JsonSerializer.Serialize(element, Unescaped);

    extension(Row row)
    {
        /// <summary>O oră din bază (ora României), cu decalajul zilei.</summary>
        public DateTimeOffset GetTime(string column) => RomanianClock.At(row.GetDateTime(column));

        public DateTimeOffset? GetTimeOrNull(string column) => row.Has(column) ? row.GetTime(column) : null;

        /// <summary>O zi: coloană <c>date</c> sau text <c>yyyy-MM-dd</c>.</summary>
        public DateOnly GetDay(string column) => row[column] switch
        {
            DateOnly day => day,
            DateTime time => DateOnly.FromDateTime(time),
            _ => ParseDay(row.GetString(column)),
        };

        public int? GetInt32OrNull(string column) => row.Has(column) ? row.GetInt32(column) : null;

        public double? GetDoubleOrNull(string column) => row.Has(column) ? row.GetDouble(column) : null;
    }
}
