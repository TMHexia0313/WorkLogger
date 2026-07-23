namespace WorkLogger.Models;

/// <summary>
/// 週次集計の 1 週分 (月曜始まり・その月の第 N 週、ADR-0043 想定)。
/// </summary>
/// <param name="WeekOfMonth">その月の第 N 週 (1 始まり)。</param>
/// <param name="WeekStart">週の月曜日 (業務日ベースの DateOnly)。</param>
/// <param name="WeekEnd">週の日曜日。</param>
/// <param name="TotalWorkMinutes">その週の作業時間合計 (分)。</param>
/// <param name="EntryCount">その週の集計対象 Work エントリ数。</param>
public record WeeklySummary(
    int WeekOfMonth,
    DateOnly WeekStart,
    DateOnly WeekEnd,
    double TotalWorkMinutes,
    int EntryCount
)
{
    public double TotalWorkHours => TotalWorkMinutes / 60.0;
}