namespace WorkLogger.Models;

/// <summary>
/// 作業分類 (Phase 6.5)。
/// </summary>
/// <param name="Name">表示名 (チケット件名 or 手動分類名)。</param>
/// <param name="RedmineIssueId">
/// Redmine チケット番号。手動分類の場合は null。
/// Phase 7 で time_entries の issue_id として使用。
/// </param>
/// <remarks>
/// 「作業分類＝チケット」の設計 (ADR-0030)。
/// - 手動分類: RedmineIssueId = null
/// - Redmine チケット: RedmineIssueId あり
/// 作業開始時に Activity を選択すると、RedmineIssueId が自動紐付けされる。
/// </remarks>
public record Activity(
    string Name,
    string? RedmineIssueId
);