using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finanzuebersicht.Application.UseCases.Widgets;

namespace Finanzuebersicht.Presentation.Services.Widgets;

/// <summary>
/// JSON shape shared with the Swift extension (<c>WidgetSnapshot.swift</c>): camelCase, enums as camelCase
/// strings, calendar days as <c>yyyy-MM-dd</c> and UTC timestamps (<see cref="WidgetSnapshot.GeneratedAt"/>) as ISO 8601.
/// </summary>
public static class WidgetSnapshotSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase),
            new DayOrTimestampConverter()
        }
    };

    public static string Serialize(WidgetSnapshot snapshot) => JsonSerializer.Serialize(snapshot, Options);

    /// <summary>UTC values are timestamps; all other dates in the snapshot are calendar days.</summary>
    private sealed class DayOrTimestampConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => DateTime.Parse(reader.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.Kind == DateTimeKind.Utc
                ? value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
                : value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}
