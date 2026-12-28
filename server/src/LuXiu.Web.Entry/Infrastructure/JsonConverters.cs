using System.Text.Json;
using System.Text.Json.Serialization;

sealed class IdJson : JsonConverter<long>
{
    /// <summary>从字符串或数字读取标识。</summary>
    public override long Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && long.TryParse(reader.GetString(), out var v) ? v :
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out v) ? v : throw new JsonException();
    /// <summary>按十进制字符串输出标识。</summary>
    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
sealed class InstantJson(TimeZoneInfo zone) : JsonConverter<DateTime>
{
    /// <summary>读取时间值。</summary>
    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !reader.TryGetDateTime(out var date)) throw new JsonException();
        return date.Kind == DateTimeKind.Unspecified ? TimeZoneInfo.ConvertTimeToUtc(date, zone) : date.ToUniversalTime();
    }
    /// <summary>输出标准时间文本。</summary>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)), zone));
}
