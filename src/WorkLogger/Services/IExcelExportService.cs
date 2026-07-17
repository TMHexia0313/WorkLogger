using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 集計結果を Excel ファイルにエクスポートするサービスの契約 (Phase 2.2 段階 3)。
/// </summary>
public interface IExcelExportService
{
    /// <summary>
    /// 集計結果と生データを 3 シート構成の Excel ファイルに出力する。
    /// </summary>
    /// <param name="summary">集計結果 (サマリ + プロジェクト別)。</param>
    /// <param name="workEntries">Work エントリの生データ (詳細シート用)。</param>
    /// <param name="filePath">出力先ファイルパス。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <remarks>
    /// <para>
    /// 3 シート構成:
    /// - シート 1 (サマリ): タイトル、期間、業務/作業時間、プロジェクト別集計
    /// - シート 2 (詳細): 全 Work エントリを時系列順に表示
    /// - シート 3 (クロス集計): プロジェクト × 作業分類のマトリクス
    /// </para>
    /// </remarks>
    Task ExportAsync(
        SummaryResult summary,
        IReadOnlyList<WorkEntry> workEntries,
        string filePath,
        CancellationToken cancellationToken = default);
}