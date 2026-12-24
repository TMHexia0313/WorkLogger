using WorkLogger.Models;
using WorkLogger.Models.Redmine;

namespace WorkLogger.Services;

/// <summary>
/// Redmine REST API クライアントの抽象 (ADR-0040 / v1.3.1)。
/// テスト時に fake へ差し替えるために導入。
/// </summary>
public interface IRedmineClient : IDisposable
{
    Task<(bool Success, string Message)> TestConnectionAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RedmineProject>> GetAllProjectsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RedmineActivity>> GetTimeEntryActivitiesAsync(
        CancellationToken cancellationToken = default);

    /// <summary>成功は true、明確な登録失敗は false、結果不明は例外。</summary>
    Task<(bool Success, string Message)> PostTimeEntryAsync(
        TimeEntrySubmission submission,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RedmineLeafIssue>> GetLeafIssuesAsync(
        string projectId,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TicketNode>> GetTicketNodesAsync(
        string projectId,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default);
}