namespace WorkLogger.Models.Redmine;

/// <summary>
/// Redmine に送信する time_entry 1 件 (日次×issue_id 合算後、Phase 7)。
/// </summary>
/// <param name="IssueId">Redmine チケット番号。</param>
/// <param name="SpentOn">作業日。</param>
/// <param name="Hours">合算作業時間 (時間)。</param>
/// <param name="Comments">コメント (複数 Description 結合)。</param>
/// <param name="ActivityId">作業分類 ID (送信画面で選択、デフォルトあり)。</param>
/// <param name="SourceEntryIds">
/// この送信の元になった WorkEntry の Id リスト。
/// 送信成功後、これらの SyncedToRedmine を true にする。
/// </param>
public record TimeEntrySubmission(
    string IssueId,
    DateOnly SpentOn,
    double Hours,
    string Comments,
    int ActivityId,
    IReadOnlyList<Guid> SourceEntryIds,
    string ActivityName,
    string ProjectDisplayName
);