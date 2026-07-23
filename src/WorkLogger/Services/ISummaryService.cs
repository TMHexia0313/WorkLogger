using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 稼働時間の集計を提供するサービスの契約 (Phase 2.2)。
/// </summary>
public interface ISummaryService
{
    /// <summary>
    /// 指定期間の稼働時間を集計する。
    /// </summary>
    /// <param name="from">集計期間の開始 (含む)。</param>
    /// <param name="to">集計期間の終了 (含む)。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>集計結果 (プロジェクト別、作業分類別の内訳を含む)。</returns>
    /// <remarks>
    /// <para>
    /// Work エントリのみを集計対象とする (BusinessStart は業務時間合計に使用)。
    /// EndTime が null のエントリはスキップし、SkippedEntryCount に含める。
    /// </para>
    /// </remarks>
    Task<SummaryResult> SummarizeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);
    /// <summary>指定月を週次 (月曜始まり・第N週) に集計する (ADR-0043)。</summary>
    Task<IReadOnlyList<WeeklySummary>> SummarizeWeeklyAsync(
        int year, int month, CancellationToken cancellationToken = default);

    /// <summary>指定月と前月(暦月)を比較する (総計＋プロジェクト別)。</summary>
    Task<MonthComparisonResult> CompareWithPreviousMonthAsync(
        int year, int month, CancellationToken cancellationToken = default);

}