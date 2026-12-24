using WorkLogger.Models;
using WorkLogger.Models.Redmine;

namespace WorkLogger.Services;

/// <summary>
/// 未同期の WorkEntry を time_entries 送信用に集計するサービス (Phase 7)。
/// </summary>
/// <remarks>
/// 日次 × issue_id で合算 (設計判断 B)。
/// - 対象: SyncedToRedmine=false + RedmineIssueId あり + EndTime あり
/// - hours: Duration 合計
/// - comments: 複数 Description を結合
/// </remarks>
public class TimeEntryAggregator
{
    private readonly IStorageService _storage;
    private readonly IProjectRepository _projectRepo;

    public TimeEntryAggregator(IStorageService storage, IProjectRepository projectRepo)
    {
        _storage = storage;
        _projectRepo = projectRepo;
    }

    public Task<int?> CountPendingOutsideAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
        => _storage.CountPendingOutsideAsync(from, to, ct);

    internal static double TotalHours(IEnumerable<WorkEntry> entries) =>
        Math.Round(entries.Sum(e => e.Duration?.TotalHours ?? 0), 2, MidpointRounding.AwayFromZero);

    internal static string Comments(IEnumerable<WorkEntry> entries) =>
        string.Join("; ", entries.Select(e => e.Description).Where(d => !string.IsNullOrWhiteSpace(d)));

    /// <summary>
    /// 指定期間の未同期エントリを集計して送信対象リストを返す。
    /// </summary>
    /// <param name="from">集計開始日。</param>
    /// <param name="to">集計終了日。</param>
    /// <param name="defaultActivityId">デフォルト作業分類 ID。</param>
    /// <returns>日次×issue_id で合算した送信対象リスト。</returns>
    public async Task<IReadOnlyList<TimeEntrySubmission>> AggregateAsync(
        DateOnly from,
        DateOnly to,
        int defaultActivityId,
        CancellationToken cancellationToken = default)
    {
        return (await AggregateWithPendingAsync(from, to, defaultActivityId, cancellationToken)).Submissions;
    }

    public async Task<(IReadOnlyList<TimeEntrySubmission> Submissions, IReadOnlyList<PendingSubmission> Pending)>
        AggregateWithPendingAsync(DateOnly from, DateOnly to, int defaultActivityId,
            CancellationToken cancellationToken = default)
    {
        // プロジェクト一覧を取得 (名前解決用)
        var projects = await _projectRepo.LoadAllAsync(cancellationToken);
        
        // 期間内の全 Work エントリを収集
        var allEntries = new List<WorkEntry>();
        var current = from;
        while (current <= to)
        {
            var dayEntries = await _storage.ReadByBusinessDateAsync(current, cancellationToken);
            allEntries.AddRange(dayEntries);
            current = current.AddDays(1);
        }

        // 送信対象を絞り込み
        // - Work エントリ
        // - EndTime あり (完了)
        // - RedmineIssueId あり (チケット紐付け)
        // - SyncedToRedmine=false (未同期)
        var targets = allEntries
            .Where(e => e.Type == EntryType.Work
                     && e.EndTime is not null
                     && !string.IsNullOrWhiteSpace(e.RedmineIssueId)
                     && !e.SyncedToRedmine
                     && e.PendingSubmission is null)
            .ToList();

        // 日次 × issue_id で合算 (判断 B)
        var submissions = targets
            .GroupBy(e => new { e.BusinessDate, e.RedmineIssueId })
            .Select(g =>
            {
                var first = g.First();
                var projectName = projects
                    .FirstOrDefault(p => p.Id == first.ProjectId)?.DisplayName
                    ?? first.ProjectId ?? "(不明)";

                return new TimeEntrySubmission(
                    IssueId: g.Key.RedmineIssueId!,
                    SpentOn: g.Key.BusinessDate,
                    Hours: TotalHours(g),
                    Comments: Comments(g),
                    ActivityId: defaultActivityId,  // デフォルト (送信画面で変更可)
                    SourceEntryIds: g.Select(e => e.Id).ToList(),
                    ActivityName: first.ActivityCategory ?? "(不明)",
                    ProjectDisplayName: projectName);
            })
            .Where(s => s.Hours > 0)
            .OrderBy(s => s.SpentOn)
            .ThenBy(s => s.IssueId)
            .ToList();

        var pending = allEntries.Select(e => e.PendingSubmission).OfType<PendingSubmission>()
            .DistinctBy(p => p.AttemptId).ToList();
        return (submissions, pending);
    }
}