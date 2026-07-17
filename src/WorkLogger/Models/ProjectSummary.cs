namespace WorkLogger.Models;

/// <summary>
/// プロジェクト別の集計結果 (Phase 2.2)。
/// </summary>
/// <param name="ProjectId">プロジェクトの内部 ID。</param>
/// <param name="ProjectDisplayName">プロジェクト表示名 (未解決なら ProjectId をそのまま)。</param>
/// <param name="TotalMinutes">合計作業時間 (分)。</param>
/// <param name="ActivitySummaries">作業分類別の内訳。</param>
/// <param name="EntryCount">集計に含まれるエントリ数。</param>
/// <remarks>
/// TotalMinutes と ActivitySummaries.Sum(a =&gt; a.TotalMinutes) は常に一致する
/// (整合性は SummaryService の実装で保証)。
/// </remarks>
public record ProjectSummary(
    string ProjectId,
    string ProjectDisplayName,
    double TotalMinutes,
    IReadOnlyList<ActivitySummary> ActivitySummaries,
    int EntryCount
)
{
    /// <summary>合計作業時間 (時間、小数点付き)。</summary>
    public double TotalHours => TotalMinutes / 60.0;
}