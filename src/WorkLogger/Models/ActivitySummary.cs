namespace WorkLogger.Models;

/// <summary>
/// 作業分類別の集計結果 (Phase 2.2)。
/// </summary>
/// <param name="ActivityCategory">作業分類 (メール対応、開発 等)。</param>
/// <param name="TotalMinutes">合計時間 (分)。</param>
/// <param name="EntryCount">集計に含まれるエントリ数。</param>
public record ActivitySummary(
    string ActivityCategory,
    double TotalMinutes,
    int EntryCount
)
{
    /// <summary>合計時間 (時間、小数点付き)。</summary>
    public double TotalHours => TotalMinutes / 60.0;
}