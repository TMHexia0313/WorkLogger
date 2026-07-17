using System.Globalization;
using WorkLogger.Models.Import;

namespace WorkLogger.Services;

/// <summary>
/// スマホ記録テキストをパースするサービス (Phase 8)。
/// </summary>
/// <remarks>
/// 形式: 作業内容,yyyy/MM/dd HH:mm:ss JST,yyyy/MM/dd HH:mm:ss JST
/// 1 行 1 レコード。不正な行はスキップ。
/// </remarks>
public class ImportParser
{
    // JST = +09:00
    private static readonly TimeSpan JstOffset = TimeSpan.FromHours(9);

    /// <summary>
    /// パース結果。
    /// </summary>
    /// <param name="Records">正常にパースできたレコード。</param>
    /// <param name="SkippedLines">スキップした行 (不正な行) の内容。</param>
    public record ParseResult(
        IReadOnlyList<ParsedRecord> Records,
        IReadOnlyList<string> SkippedLines
    );

    /// <summary>
    /// テキストをパースしてレコードのリストを返す。
    /// </summary>
    public ParseResult Parse(string text)
    {
        var records = new List<ParsedRecord>();
        var skipped = new List<string>();

        if (string.IsNullOrWhiteSpace(text))
        {
            return new ParseResult(records, skipped);
        }

        // 改行で行分割
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            // "," で分割
            var parts = trimmed.Split(',');

            // 列数チェック (作業内容, 開始, 終了 = 3 列)
            if (parts.Length != 3)
            {
                skipped.Add(trimmed);
                continue;
            }

            var description = parts[0].Trim();
            // 作業内容が空はスキップ
            if (string.IsNullOrEmpty(description))
            {
                skipped.Add(trimmed);
                continue;
            }

            // 日付パース
            if (!TryParseJstDate(parts[1].Trim(), out var start) ||
                !TryParseJstDate(parts[2].Trim(), out var end))
            {
                skipped.Add(trimmed);
                continue;
            }

            // ADR-0035: 時系列の妥当性チェック。開始が終了より後の行はスキップ。
            //           (start == end は 0 分作業として許容し、後段のドロップに委ねる)
            if (start > end)
            {
                skipped.Add(trimmed);
                continue;
            }

            records.Add(new ParsedRecord(description, start, end));
        }

        return new ParseResult(records, skipped);
    }

    /// <summary>
    /// "yyyy/MM/dd HH:mm:ss JST" 形式を DateTimeOffset (+09:00) に変換。
    /// </summary>
    private static bool TryParseJstDate(string text, out DateTimeOffset result)
    {
        result = default;

        // " JST" を除去
        var cleaned = text.Replace("JST", "").Trim();

        // 時・分・秒が 1〜2 桁両対応 (iOS ショートカットは 1 桁時を出す)
        string[] formats =
        {
        "yyyy/MM/dd H:m:s",
        "yyyy/MM/dd HH:mm:ss",
    };

        if (DateTime.TryParseExact(
            cleaned,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var dt))
        {
            result = new DateTimeOffset(dt, JstOffset);
            return true;
        }

        return false;
    }
}