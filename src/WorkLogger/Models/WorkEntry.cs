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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EditedAfterSync { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingSubmission? PendingSubmission { get; init; }

    // ADR-0035: 生成時の不変条件。EndTime があるなら StartTime 以降でなければならない。
    //   primary constructor の StartTime パラメータを参照して EndTime を初期化する。
    //   ※ with 式 (コピーコンストラクタ) 経由の変更はこの初期化子を通らない。
    //     new 経路 / ImportParser / 履歴編集VM の三重で逆転を防ぐ設計 (ADR-0035)。
    public DateTimeOffset? EndTime { get; init; } = ValidateEndTime(StartTime, EndTime);

    private static DateTimeOffset? ValidateEndTime(DateTimeOffset start, DateTimeOffset? end)
    {
        if (end is { } e && e < start)
        {
            throw new ArgumentException(
                $"EndTime ({e:o}) は StartTime ({start:o}) より前にできません。", nameof(EndTime));
        }
        return end;
    }

    /// <summary>
    /// 経過時間（<see cref="EndTime"/> が null の場合は null）。
    /// </summary>
    [JsonIgnore]
    public TimeSpan? Duration => EndTime - StartTime;

    /// <summary>
    /// エントリが進行中（未終了）かどうか。
    /// </summary>
    [JsonIgnore]
    public bool IsInProgress => EndTime is null;
}

/// <summary>POST 前に各元行へ記録する送信内容。AttemptId はローカル照合専用。</summary>
public sealed record PendingSubmission(Guid AttemptId, DateOnly SpentOn, string IssueId,
    double Hours, int ActivityId, string Comments, DateTimeOffset PreparedAt)
{
    public override string ToString() =>
        $"{SpentOn:yyyy-MM-dd}  #{IssueId}  {Hours:F2}h  分類ID {ActivityId}  送信準備 {PreparedAt:MM/dd HH:mm:ss}  {Comments}";
}
