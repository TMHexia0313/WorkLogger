using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// JSONL からの稼働時間集計を提供する実装 (Phase 2.2)。
/// </summary>
/// <remarks>
/// <para>
/// LINQ の GroupBy でプロジェクト別・作業分類別に集計する。
/// EndTime null のエントリはスキップして SkippedEntryCount にカウント。
/// </para>
/// <para>
/// 集計期間は月次を想定するが、任意の期間を指定可能 (柔軟性優先)。
/// </para>
/// </remarks>
public class SummaryService : ISummaryService
{
    private readonly IStorageService _storage;
    private readonly IProjectRepository _projectRepo;

    /// <summary>
    /// <see cref="SummaryService"/> の新しいインスタンスを初期化する。
    /// </summary>
    public SummaryService(IStorageService storage, IProjectRepository projectRepo)
    {
        _storage = storage;
        _projectRepo = projectRepo;
    }

    /// <inheritdoc/>
    public async Task<SummaryResult> SummarizeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        // ─── 1. 指定期間のエントリを読み込む ───
        var allEntries = await LoadEntriesInPeriodAsync(from, to, cancellationToken);

        // ─── 2. Work エントリと BusinessStart エントリに分離 ───
        var workEntries = allEntries.Where(e => e.Type == EntryType.Work).ToList();
        var businessEntries = allEntries.Where(e => e.Type == EntryType.BusinessStart).ToList();

        // ─── 3. プロジェクトマスタ読み込み (表示名解決用) ───
        var projects = await _projectRepo.LoadAllAsync(cancellationToken);
        var projectNameMap = projects.ToDictionary(p => p.Id, p => p.DisplayName);

        // ─── 4. Work エントリの集計 ───
        var (projectSummaries, totalWorkMinutes, skippedCount) =
            SummarizeWorkEntries(workEntries, projectNameMap);

        // ─── 5. BusinessStart の業務時間合計 ───
        var totalBusinessMinutes = SumBusinessMinutes(businessEntries);

        // ─── 6. 結果を返す ───
        return new SummaryResult(
            PeriodFrom: from,
            PeriodTo: to,
            ProjectSummaries: projectSummaries,
            TotalWorkMinutes: totalWorkMinutes,
            TotalBusinessMinutes: totalBusinessMinutes,
            TotalWorkEntryCount: workEntries.Count - skippedCount,
            SkippedEntryCount: skippedCount
        );
    }

    /// <summary>
    /// 指定期間の全エントリを読み込む (月次ファイルを跨いで対応)。
    /// </summary>
    private async Task<IReadOnlyList<WorkEntry>> LoadEntriesInPeriodAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var results = new List<WorkEntry>();

        // 期間内の各業務日について読み込み
        var currentDate = DateOnly.FromDateTime(from.DateTime);
        var endDate = DateOnly.FromDateTime(to.DateTime);

        while (currentDate <= endDate)
        {
            var dayEntries = await _storage.ReadByBusinessDateAsync(currentDate, cancellationToken);
            results.AddRange(dayEntries);
            currentDate = currentDate.AddDays(1);
        }

        return results;
    }

    /// <summary>
    /// Work エントリをプロジェクト別・作業分類別に集計する。
    /// </summary>
    private static (
        IReadOnlyList<ProjectSummary> ProjectSummaries,
        double TotalWorkMinutes,
        int SkippedCount
    ) SummarizeWorkEntries(
        IReadOnlyList<WorkEntry> workEntries,
        IReadOnlyDictionary<string, string> projectNameMap)
    {
        int skippedCount = 0;

        // ─── EndTime null のエントリをスキップ ───
        var validEntries = new List<WorkEntry>();
        foreach (var entry in workEntries)
        {
            if (entry.EndTime is null)
            {
                skippedCount++;
                System.Diagnostics.Debug.WriteLine(
                    $"[SummaryService] EndTime null のエントリをスキップ: Id={entry.Id}, StartTime={entry.StartTime}");
                continue;
            }
            validEntries.Add(entry);
        }

        // ─── プロジェクト別 GroupBy ───
        var projectGroups = validEntries
            .GroupBy(e => e.ProjectId ?? "(未設定)")
            .Select(pg =>
            {
                var projectId = pg.Key;
                var projectEntries = pg.ToList();

                // 作業分類別のネスト GroupBy
                var activitySummaries = projectEntries
                    .GroupBy(e => e.ActivityCategory ?? "(未設定)")
                    .Select(ag => new ActivitySummary(
                        ActivityCategory: ag.Key,
                        TotalMinutes: ag.Sum(e => CalcDurationMinutes(e)),
                        EntryCount: ag.Count()))
                    .OrderByDescending(a => a.TotalMinutes)
                    .ToList();

                var totalMinutes = projectEntries.Sum(e => CalcDurationMinutes(e));

                // プロジェクト表示名解決
                var displayName = projectNameMap.TryGetValue(projectId, out var name)
                    ? name
                    : projectId;

                return new ProjectSummary(
                    ProjectId: projectId,
                    ProjectDisplayName: displayName,
                    TotalMinutes: totalMinutes,
                    ActivitySummaries: activitySummaries,
                    EntryCount: projectEntries.Count);
            })
            .OrderByDescending(p => p.TotalMinutes)
            .ToList();

        var totalWorkMinutes = projectGroups.Sum(p => p.TotalMinutes);

        return (projectGroups, totalWorkMinutes, skippedCount);
    }

    /// <summary>
    /// BusinessStart エントリの合計業務時間を計算する。
    /// </summary>
    private static double SumBusinessMinutes(IReadOnlyList<WorkEntry> businessEntries)
    {
        double total = 0;
        foreach (var entry in businessEntries)
        {
            if (entry.EndTime is null)
            {
                // BusinessStart で EndTime null は稀 (通常業務終了時に確定)
                System.Diagnostics.Debug.WriteLine(
                    $"[SummaryService] BusinessStart で EndTime null: Id={entry.Id}");
                continue;
            }
            total += CalcDurationMinutes(entry);
        }
        return total;
    }

    /// <summary>
    /// エントリの経過時間 (分) を計算する。
    /// </summary>
    private static double CalcDurationMinutes(WorkEntry entry)
    {
        if (entry.EndTime is null) return 0;
        return (entry.EndTime.Value - entry.StartTime).TotalMinutes;
    }
}