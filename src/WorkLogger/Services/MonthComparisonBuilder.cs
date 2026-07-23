using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>当月・前月の SummaryResult を突合して前月比を作る純粋ロジック。</summary>
public static class MonthComparisonBuilder
{
    public static MonthComparisonResult Build(SummaryResult current, SummaryResult previous)
    {
        // 総計
        var total = new MonthComparison(
            Label: "総稼働", ProjectId: null,
            CurrentMinutes: current.TotalWorkMinutes,
            PreviousMinutes: previous.TotalWorkMinutes);

        // プロジェクト別: 両月のIdを和集合で突合 (新規/消滅も行として残す)
        var curMap = current.ProjectSummaries.ToDictionary(p => p.ProjectId);
        var prevMap = previous.ProjectSummaries.ToDictionary(p => p.ProjectId);
        var allIds = curMap.Keys.Union(prevMap.Keys);

        var byProject = allIds
            .Select(id =>
            {
                var c = curMap.TryGetValue(id, out var cp) ? cp : null;
                var p = prevMap.TryGetValue(id, out var pp) ? pp : null;
                var label = c?.ProjectDisplayName ?? p?.ProjectDisplayName ?? id;
                return new MonthComparison(
                    Label: label, ProjectId: id,
                    CurrentMinutes: c?.TotalMinutes ?? 0,
                    PreviousMinutes: p?.TotalMinutes ?? 0);
            })
            .OrderByDescending(m => m.DiffMinutes)   // 増えた順
            .ToList();

        return new MonthComparisonResult(total, byProject);
    }
}