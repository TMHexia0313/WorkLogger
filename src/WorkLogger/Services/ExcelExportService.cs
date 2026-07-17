using ClosedXML.Excel;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// ClosedXML による Excel エクスポート実装 (Phase 2.2 段階 3)。
/// </summary>
/// <remarks>
/// 3 シート構成の月次工数報告を出力する。
/// ファイル I/O は Task.Run で別スレッド実行 (UI スレッドをブロックしない)。
/// </remarks>
public class ExcelExportService : IExcelExportService
{
    private readonly IProjectRepository _projectRepo;

    /// <summary>
    /// <see cref="ExcelExportService"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="projectRepo">プロジェクト名解決用のリポジトリ。</param>
    public ExcelExportService(IProjectRepository projectRepo)
    {
        _projectRepo = projectRepo;
    }

    /// <inheritdoc/>
    public async Task ExportAsync(
        SummaryResult summary,
        IReadOnlyList<WorkEntry> workEntries,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        // プロジェクト名の解決マップを準備
        var projects = await _projectRepo.LoadAllAsync(cancellationToken);
        var projectNameMap = projects.ToDictionary(p => p.Id, p => p.DisplayName);

        // ClosedXML のファイル書き込みは同期 API なので Task.Run で別スレッド化
        await Task.Run(() =>
        {
            using var workbook = new XLWorkbook();

            CreateSummarySheet(workbook, summary);
            CreateDetailSheet(workbook, workEntries, projectNameMap);
            CreateCrossTabSheet(workbook, workEntries, projectNameMap);

            workbook.SaveAs(filePath);
        }, cancellationToken);
    }

    /// <summary>
    /// シート 1: サマリを作成する。
    /// </summary>
    private static void CreateSummarySheet(XLWorkbook workbook, SummaryResult summary)
    {
        var sheet = workbook.Worksheets.Add("サマリ");

        // ─── ヘッダ ───
        sheet.Cell("A1").Value = "稼働時間集計";
        sheet.Cell("A1").Style.Font.Bold = true;
        sheet.Cell("A1").Style.Font.FontSize = 16;

        sheet.Cell("A2").Value = "対象期間:";
        sheet.Cell("B2").Value = $"{summary.PeriodFrom:yyyy-MM-dd} 〜 {summary.PeriodTo:yyyy-MM-dd}";

        sheet.Cell("A3").Value = "生成日時:";
        sheet.Cell("B3").Value = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss");

        // ─── サマリ数値 ───
        sheet.Cell("A5").Value = "■ サマリ";
        sheet.Cell("A5").Style.Font.Bold = true;

        sheet.Cell("A6").Value = "業務時間合計:";
        sheet.Cell("B6").Value = summary.TotalBusinessHours;
        sheet.Cell("B6").Style.NumberFormat.Format = "0.00\"h\"";

        sheet.Cell("A7").Value = "作業時間合計:";
        sheet.Cell("B7").Value = summary.TotalWorkHours;
        sheet.Cell("B7").Style.NumberFormat.Format = "0.00\"h\"";
        sheet.Cell("C7").Value = $"({summary.TotalWorkEntryCount} 件)";

        sheet.Cell("A8").Value = "業務中の空白時間:";
        sheet.Cell("B8").Value = summary.GapHours;
        sheet.Cell("B8").Style.NumberFormat.Format = "0.00\"h\"";

        // ─── プロジェクト別テーブル ───
        sheet.Cell("A10").Value = "■ プロジェクト別";
        sheet.Cell("A10").Style.Font.Bold = true;

        int row = 11;
        // テーブルヘッダ
        sheet.Cell(row, 1).Value = "プロジェクト";
        sheet.Cell(row, 2).Value = "時間 (h)";
        sheet.Cell(row, 3).Value = "件数";

        var headerRange = sheet.Range(row, 1, row, 3);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;
        headerRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        headerRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        // データ行
        row++;
        int dataStartRow = row;
        foreach (var project in summary.ProjectSummaries)
        {
            sheet.Cell(row, 1).Value = project.ProjectDisplayName;
            sheet.Cell(row, 2).Value = project.TotalHours;
            sheet.Cell(row, 2).Style.NumberFormat.Format = "0.00";
            sheet.Cell(row, 3).Value = project.EntryCount;
            row++;
        }

        // 合計行
        sheet.Cell(row, 1).Value = "合計";
        sheet.Cell(row, 1).Style.Font.Bold = true;
        sheet.Cell(row, 2).Value = summary.TotalWorkHours;
        sheet.Cell(row, 2).Style.NumberFormat.Format = "0.00";
        sheet.Cell(row, 2).Style.Font.Bold = true;
        sheet.Cell(row, 3).Value = summary.TotalWorkEntryCount;
        sheet.Cell(row, 3).Style.Font.Bold = true;

        // テーブル全体に罫線
        var tableRange = sheet.Range(dataStartRow - 1, 1, row, 3);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        // 列幅自動調整
        sheet.Columns().AdjustToContents();
    }

    /// <summary>
    /// シート 2: 詳細 (全 Work エントリを時系列順) を作成する。
    /// </summary>
    private static void CreateDetailSheet(
        XLWorkbook workbook,
        IReadOnlyList<WorkEntry> workEntries,
        IReadOnlyDictionary<string, string> projectNameMap)
    {
        var sheet = workbook.Worksheets.Add("詳細");

        // ─── ヘッダ ───
        var headers = new[]
        {
            "日付", "開始", "終了", "時間 (h)",
            "プロジェクト", "作業分類", "作業内容",
            "Redmine", "メモ"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        var headerRange = sheet.Range(1, 1, 1, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;
        headerRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        headerRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        // ─── データ行 (Work エントリのみ、時系列順) ───
        var sortedEntries = workEntries
            .Where(e => e.Type == EntryType.Work && e.EndTime is not null)
            .OrderBy(e => e.StartTime)
            .ToList();

        int row = 2;
        foreach (var entry in sortedEntries)
        {
            var duration = (entry.EndTime!.Value - entry.StartTime).TotalHours;

            sheet.Cell(row, 1).Value = entry.StartTime.DateTime.ToString("yyyy-MM-dd");
            sheet.Cell(row, 2).Value = entry.StartTime.ToString("HH:mm");
            sheet.Cell(row, 3).Value = entry.EndTime.Value.ToString("HH:mm");
            sheet.Cell(row, 4).Value = duration;
            sheet.Cell(row, 4).Style.NumberFormat.Format = "0.00";

            // プロジェクト名解決
            var projectName = entry.ProjectId is not null
                && projectNameMap.TryGetValue(entry.ProjectId, out var name)
                ? name
                : entry.ProjectId ?? "(未設定)";
            sheet.Cell(row, 5).Value = projectName;

            sheet.Cell(row, 6).Value = entry.ActivityCategory ?? "(未設定)";
            sheet.Cell(row, 7).Value = entry.Description ?? "";
            sheet.Cell(row, 8).Value = entry.RedmineIssueId ?? "";
            sheet.Cell(row, 9).Value = entry.Notes ?? "";
            row++;
        }

        // テーブル全体に罫線
        if (sortedEntries.Count > 0)
        {
            var tableRange = sheet.Range(1, 1, row - 1, headers.Length);
            tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        }

        // 列幅自動調整
        sheet.Columns().AdjustToContents();
    }

    /// <summary>
    /// シート 3: プロジェクト × 作業分類のクロス集計を作成する。
    /// </summary>
    private static void CreateCrossTabSheet(
        XLWorkbook workbook,
        IReadOnlyList<WorkEntry> workEntries,
        IReadOnlyDictionary<string, string> projectNameMap)
    {
        var sheet = workbook.Worksheets.Add("クロス集計");

        // Work エントリのみ集計対象
        var validEntries = workEntries
            .Where(e => e.Type == EntryType.Work && e.EndTime is not null)
            .ToList();

        // プロジェクト一覧 (時間の多い順)
        var projectList = validEntries
            .GroupBy(e => e.ProjectId ?? "(未設定)")
            .Select(g => new
            {
                ProjectId = g.Key,
                TotalHours = g.Sum(e => (e.EndTime!.Value - e.StartTime).TotalHours)
            })
            .OrderByDescending(p => p.TotalHours)
            .Select(p => p.ProjectId)
            .ToList();

        // 作業分類一覧 (時間の多い順)
        var activityList = validEntries
            .GroupBy(e => e.ActivityCategory ?? "(未設定)")
            .Select(g => new
            {
                Activity = g.Key,
                TotalHours = g.Sum(e => (e.EndTime!.Value - e.StartTime).TotalHours)
            })
            .OrderByDescending(a => a.TotalHours)
            .Select(a => a.Activity)
            .ToList();

        // ─── ヘッダ行 ───
        sheet.Cell(1, 1).Value = "プロジェクト＼作業分類";
        for (int i = 0; i < activityList.Count; i++)
        {
            sheet.Cell(1, i + 2).Value = activityList[i];
        }
        sheet.Cell(1, activityList.Count + 2).Value = "合計";

        var headerRange = sheet.Range(1, 1, 1, activityList.Count + 2);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;

        // ─── データ行 (プロジェクトごと) ───
        int row = 2;
        foreach (var projectId in projectList)
        {
            // プロジェクト名解決
            var projectName = projectNameMap.TryGetValue(projectId, out var name)
                ? name
                : projectId;
            sheet.Cell(row, 1).Value = projectName;

            double rowTotal = 0;
            for (int i = 0; i < activityList.Count; i++)
            {
                var activity = activityList[i];
                var cellValue = validEntries
                    .Where(e =>
                        (e.ProjectId ?? "(未設定)") == projectId &&
                        (e.ActivityCategory ?? "(未設定)") == activity)
                    .Sum(e => (e.EndTime!.Value - e.StartTime).TotalHours);

                sheet.Cell(row, i + 2).Value = cellValue;
                sheet.Cell(row, i + 2).Style.NumberFormat.Format = "0.00";
                rowTotal += cellValue;
            }

            // 行合計
            sheet.Cell(row, activityList.Count + 2).Value = rowTotal;
            sheet.Cell(row, activityList.Count + 2).Style.NumberFormat.Format = "0.00";
            sheet.Cell(row, activityList.Count + 2).Style.Font.Bold = true;
            row++;
        }

        // ─── 合計行 ───
        sheet.Cell(row, 1).Value = "合計";
        sheet.Cell(row, 1).Style.Font.Bold = true;

        double grandTotal = 0;
        for (int i = 0; i < activityList.Count; i++)
        {
            var activity = activityList[i];
            var colTotal = validEntries
                .Where(e => (e.ActivityCategory ?? "(未設定)") == activity)
                .Sum(e => (e.EndTime!.Value - e.StartTime).TotalHours);

            sheet.Cell(row, i + 2).Value = colTotal;
            sheet.Cell(row, i + 2).Style.NumberFormat.Format = "0.00";
            sheet.Cell(row, i + 2).Style.Font.Bold = true;
            grandTotal += colTotal;
        }

        // 総合計
        sheet.Cell(row, activityList.Count + 2).Value = grandTotal;
        sheet.Cell(row, activityList.Count + 2).Style.NumberFormat.Format = "0.00";
        sheet.Cell(row, activityList.Count + 2).Style.Font.Bold = true;
        sheet.Cell(row, activityList.Count + 2).Style.Fill.BackgroundColor = XLColor.LightYellow;

        // テーブル全体に罫線
        var tableRange = sheet.Range(1, 1, row, activityList.Count + 2);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        // 列幅自動調整
        sheet.Columns().AdjustToContents();
    }
}