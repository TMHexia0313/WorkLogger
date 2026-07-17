namespace WorkLogger.Models.Import;

/// <summary>
/// スマホ記録テキストのパース結果 1 件 (Phase 8)。
/// </summary>
/// <param name="Description">作業内容。</param>
/// <param name="StartTime">開始時刻。</param>
/// <param name="EndTime">終了時刻。</param>
public record ParsedRecord(
    string Description,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime
);