namespace WorkLogger.Models;

/// <summary>
/// 集計全体の結果 (Phase 2.2)。
/// </summary>
/// <param name="PeriodFrom">集計期間の開始 (含む)。</param>
/// <param name="PeriodTo">集計期間の終了 (含む)。</param>
/// <param name="ProjectSummaries">プロジェクト別集計 (合計時間の降順)。</param>
/// <param name="TotalWorkMinutes">全プロジェクト合計の作業時間 (分)。</param>
/// <param name="TotalBusinessMinutes">業務時間合計 (BusinessStart エントリの合計、分)。</param>
/// <param name="TotalWorkEntryCount">集計対象の Work エントリ数。</param>
/// <param name="SkippedEntryCount">EndTime null 等でスキップされたエントリ数。</param>
/// <remarks>
/// <para>
/// 業務時間 (TotalBusinessMinutes) と作業時間 (TotalWorkMinutes) は別集計。
/// 業務時間 - 作業時間 = "業務中の空白時間" (休憩、会議準備等)。
/// </para>
/// </remarks>
public record SummaryResult(
    DateTimeOffset PeriodFrom,
    DateTimeOffset PeriodTo,
    IReadOnlyList<ProjectSummary> ProjectSummaries,
    double TotalWorkMinutes,
    double TotalBusinessMinutes,
    int TotalWorkEntryCount,
    int SkippedEntryCount
)
{
    /// <summary>全プロジェクト合計の作業時間 (時間、小数点付き)。</summary>
    public double TotalWorkHours => TotalWorkMinutes / 60.0;

    /// <summary>業務時間合計 (時間、小数点付き)。</summary>
    public double TotalBusinessHours => TotalBusinessMinutes / 60.0;

    /// <summary>業務時間中の空白時間 (時間)。</summary>
    public double GapHours => (TotalBusinessMinutes - TotalWorkMinutes) / 60.0;
}