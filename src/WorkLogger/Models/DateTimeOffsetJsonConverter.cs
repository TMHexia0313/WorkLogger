using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WorkLogger.Models;

/// <summary>
/// <see cref="DateTimeOffset"/> を秒精度の ISO 8601 形式でシリアライズするコンバータ。
/// </summary>
/// <remarks>
/// <para>
/// 標準の <see cref="DateTimeOffset"/> シリアライザはマイクロ秒精度（7桁）で出力するが、
/// 稼働時間記録用途ではオーバースペックであり、人間可読性を損なうため秒精度に丸める。
/// </para>
/// <para>
/// 書き込み時: マイクロ秒以下を切り捨てて秒精度で出力（例: <c>"2026-07-06T09:49:55+09:00"</c>）
/// 読み込み時: 標準の ISO 8601 パーサをそのまま利用（精度落ちのある値も受け入れる）
/// </para>
/// </remarks>
public class DateTimeOffsetJsonConverter : JsonConverter<DateTimeOffset>
{
    /// <summary>秒精度の ISO 8601 フォーマット。</summary>
    private const string Format = "yyyy-MM-ddTHH:mm:sszzz";

    /// <inheritdoc/>
    public override DateTimeOffset Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetString();
        if (value is null)
        {
            throw new JsonException("DateTimeOffset の値が null です。");
        }

        // 標準の DateTimeOffset パーサに任せる（精度落ちのある値も許容）
        return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public override void Write(
        Utf8JsonWriter writer,
        DateTimeOffset value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
    }
}