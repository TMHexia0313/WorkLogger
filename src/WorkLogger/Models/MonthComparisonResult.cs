namespace WorkLogger.Models;

/// <summary>前月比の全体結果 (総計 + プロジェクト別)。</summary>
public record MonthComparisonResult(
    MonthComparison Total,                             // 総稼働の前月比
    IReadOnlyList<MonthComparison> ByProject          // プロジェクト別 (差分降順)
);