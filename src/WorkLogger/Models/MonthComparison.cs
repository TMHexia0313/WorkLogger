namespace WorkLogger.Models;

/// <summary>
/// 前月比の 1 行 (総計 or プロジェクト別で共用)。
/// </summary>
/// <param name="Label">"総稼働" またはプロジェクト表示名。</param>
/// <param name="ProjectId">プロジェクト別の場合の Id。総計行は null。</param>
/// <param name="CurrentMinutes">当月の作業時間 (分)。</param>
/// <param name="PreviousMinutes">前月の作業時間 (分)。</param>
public record MonthComparison(
    string Label,
    string? ProjectId,
    double CurrentMinutes,
    double PreviousMinutes
)
{
    /// <summary>差分 (分)。当月 - 前月。</summary>
    public double DiffMinutes => CurrentMinutes - PreviousMinutes;
    public double DiffHours => DiffMinutes / 60.0;

    /// <summary>
    /// 前月比 (%)。前月 0 の場合は null (ゼロ除算回避 = "新規"/"—" 表示)。
    /// </summary>
    public double? RatioPercent =>
        PreviousMinutes <= 0 ? null : (CurrentMinutes / PreviousMinutes - 1.0) * 100.0;

    /// <summary>前月のみ存在 (当月 0)。UI で「消滅」強調用。</summary>
    public bool IsGoneThisMonth => CurrentMinutes <= 0 && PreviousMinutes > 0;
    /// <summary>当月のみ存在 (前月 0)。UI で「新規」強調用。</summary>
    public bool IsNewThisMonth => PreviousMinutes <= 0 && CurrentMinutes > 0;
}