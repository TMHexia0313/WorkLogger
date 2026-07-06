using System.Text.Json.Serialization;

namespace WorkLogger.Models;

/// <summary>
/// 業務・作業の 1 エントリを表す不変オブジェクト。
/// </summary>
/// <param name="Id">エントリの一意識別子。</param>
/// <param name="Type">エントリ種別（Work / BusinessStart 等）。</param>
/// <param name="BusinessDate">業務日（深夜跨ぎ対策。ADR-0007 参照）。</param>
/// <param name="StartTime">開始時刻（タイムゾーン付き）。</param>
/// <param name="EndTime">終了時刻。null の場合は進行中を意味する。</param>
/// <param name="Description">作業内容の自由記述。</param>
/// <param name="ProjectId">プロジェクトマスタのID（<see cref="ProjectMaster"/> と対応）。</param>
/// <param name="ActivityCategory">作業分類（設計/開発/会議 等）。</param>
/// <param name="RedmineIssueId">Redmine チケット番号。Phase 6 以降で使用。</param>
/// <param name="SyncedToRedmine">Redmine 送信済みフラグ。Phase 6 以降で使用。</param>
/// <param name="IsBackground">背景タスク（並行作業）フラグ。Phase 8 以降で使用（ADR-0010）。</param>
/// <param name="Notes">補足メモ。</param>
public record WorkEntry(
    Guid Id,
    EntryType Type,
    DateOnly BusinessDate,
    DateTimeOffset StartTime,
    DateTimeOffset? EndTime,
    string? Description,
    string? ProjectId,
    string? ActivityCategory,
    string? RedmineIssueId,
    bool SyncedToRedmine,
    bool IsBackground,
    string? Notes
)
{
    /// <summary>
    /// 経過時間（<see cref="EndTime"/> が null の場合は null）。
    /// </summary>
    /// <remarks>
    /// 計算プロパティ。永続化対象外（<see cref="StartTime"/> と <see cref="EndTime"/> から都度算出）。
    /// </remarks>
    [JsonIgnore]
    public TimeSpan? Duration => EndTime - StartTime;

    /// <summary>
    /// エントリが進行中（未終了）かどうか。
    /// </summary>
    /// <remarks>
    /// 計算プロパティ。永続化対象外（<see cref="EndTime"/> から都度算出）。
    /// </remarks>
    [JsonIgnore]
    public bool IsInProgress => EndTime is null;
}