using System.Windows;
using System.Windows.Controls;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger;

/// <summary>
/// 稼働時間集計を表示するウィンドウ (Phase 2.2 段階 2)。
/// </summary>
/// <remarks>
/// <para>
/// SummaryService から月次集計を取得し、DataGrid で表示する。
/// プロジェクト行を選択すると、下の DataGrid に作業分類の内訳が表示される。
/// </para>
/// </remarks>
public partial class SummaryWindow : Window
{
    private readonly ISummaryService _summaryService;
    private readonly IStorageService _storage;
    private readonly IExcelExportService _excelExportService;


    /// <summary>現在表示中の対象月 (月初の 00:00:00)。</summary>
    private DateTimeOffset _currentMonth;


    /// <summary>
    /// DatePicker への SelectedDate 代入時に SelectedDateChanged イベントが
    /// 発火して無限ループするのを防ぐフラグ。
    /// </summary>
    private bool _updatingDatePicker = false;


    /// <summary>
    /// <see cref="SummaryWindow"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="summaryService">集計サービス (依存性注入)。</param>
        public SummaryWindow(
        ISummaryService summaryService,
        IStorageService storage,
        IExcelExportService excelExportService)
    {
        InitializeComponent();
        _summaryService = summaryService;
        _storage = storage;
        _excelExportService = excelExportService;

        // 初期表示: 今月
        var now = DateTimeOffset.Now;
        _currentMonth = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);

        Loaded += async (s, e) =>
        {
            _updatingDatePicker = true;
            monthDatePicker.SelectedDate = _currentMonth.DateTime;
            _updatingDatePicker = false;
            await RefreshAsync();
        };
    }


    /// <summary>
    /// 現在の対象月で集計を実行し、UI を更新する。
    /// </summary>
    private async Task RefreshAsync()
    {
        try
        {
            // 期間表示更新
            // DatePicker の表示を同期 (前月/次月/今月ボタンから呼ばれた時に必要)
            _updatingDatePicker = true;
            monthDatePicker.SelectedDate = _currentMonth.DateTime;
            _updatingDatePicker = false;


            // 集計期間: 月初〜月末
            var from = _currentMonth;
            var to = _currentMonth.AddMonths(1).AddSeconds(-1);

            // 集計実行
            var summary = await _summaryService.SummarizeAsync(from, to);

            // サマリ表示更新
            totalWorkHoursText.Text = $"{summary.TotalWorkHours:F2}h ({summary.TotalWorkEntryCount} 件)";
            totalBusinessHoursText.Text = $"{summary.TotalBusinessHours:F2}h";
            gapHoursText.Text = $"{summary.GapHours:F2}h";

            // プロジェクト DataGrid 更新
            projectDataGrid.ItemsSource = summary.ProjectSummaries;

            // 選択解除 → 作業分類 DataGrid をクリア
            projectDataGrid.SelectedItem = null;
            activityDataGrid.ItemsSource = null;
            selectedProjectLabel.Text = "作業分類別 (プロジェクトを選択してください)";

            // スキップされたエントリがあれば通知
            if (summary.SkippedEntryCount > 0)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[SummaryWindow] {summary.SkippedEntryCount} 件のエントリがスキップされました");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"集計の実行に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 「前月」ボタン押下時のハンドラ。
    /// </summary>
    private async void PreviousMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _currentMonth = _currentMonth.AddMonths(-1);
        await RefreshAsync();
    }

    /// <summary>
    /// 「今月」ボタン押下時のハンドラ。
    /// </summary>
    private async void ThisMonthButton_Click(object sender, RoutedEventArgs e)
    {
        var now = DateTimeOffset.Now;
        _currentMonth = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, now.Offset);
        await RefreshAsync();
    }

    /// <summary>
    /// 「次月」ボタン押下時のハンドラ。
    /// </summary>
    private async void NextMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _currentMonth = _currentMonth.AddMonths(1);
        await RefreshAsync();
    }

    /// <summary>
    /// プロジェクト DataGrid の選択変更時のハンドラ。
    /// 選択されたプロジェクトの作業分類内訳を下の DataGrid に表示する。
    /// </summary>
    private void ProjectDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (projectDataGrid.SelectedItem is ProjectSummary selectedProject)
        {
            activityDataGrid.ItemsSource = selectedProject.ActivitySummaries;
            selectedProjectLabel.Text = $"作業分類別: {selectedProject.ProjectDisplayName}";
        }
        else
        {
            activityDataGrid.ItemsSource = null;
            selectedProjectLabel.Text = "作業分類別 (プロジェクトを選択してください)";
        }
    }

    /// <summary>
    /// 「閉じる」ボタン押下時のハンドラ。
    /// </summary>
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// 「Excel エクスポート」ボタン押下時のハンドラ。
    /// SaveFileDialog で保存先を選択させ、ExcelExportService を呼び出す。
    /// </summary>
    private async void ExportExcelButton_Click(object sender, RoutedEventArgs e)
    {
        // ─── SaveFileDialog で保存先を選択 ───
        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Excel エクスポート先の選択",
            Filter = "Excel ファイル (*.xlsx)|*.xlsx",
            DefaultExt = "xlsx",
            FileName = $"稼働時間集計_{_currentMonth:yyyyMM}.xlsx"
        };

        if (saveDialog.ShowDialog() != true)
        {
            // ユーザーがキャンセル
            return;
        }

        // ─── ボタン無効化 (処理中の 2 重クリック防止) ───
        exportExcelButton.IsEnabled = false;

        try
        {
            // ─── 集計データの取得 ───
            var from = _currentMonth;
            var to = _currentMonth.AddMonths(1).AddSeconds(-1);

            var summary = await _summaryService.SummarizeAsync(from, to);

            // ─── Work エントリの生データ取得 (詳細シート用) ───
            var allEntries = new List<WorkEntry>();
            var currentDate = DateOnly.FromDateTime(from.DateTime);
            var endDate = DateOnly.FromDateTime(to.DateTime);

            while (currentDate <= endDate)
            {
                var dayEntries = await _storage.ReadByBusinessDateAsync(currentDate);
                allEntries.AddRange(dayEntries);
                currentDate = currentDate.AddDays(1);
            }

            // ─── Excel エクスポート実行 ───
            await _excelExportService.ExportAsync(summary, allEntries, saveDialog.FileName);

            // ─── 完了通知 ───
            var result = MessageBox.Show(
                $"Excel ファイルを出力しました。\n\n{saveDialog.FileName}\n\n" +
                "ファイルを開きますか？",
                "エクスポート完了",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (result == MessageBoxResult.Yes)
            {
                // ファイルを既定のアプリで開く
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = saveDialog.FileName,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Excel エクスポートに失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            exportExcelButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// DatePicker で日付が選択された時のハンドラ。
    /// 選択された日付が属する月を対象月として集計を再実行する。
    /// </summary>
    /// <remarks>
    /// 日を選んでも "その月の初日" として扱う (月単位のジャンプ)。
    /// _updatingDatePicker フラグで、コード側からの SelectedDate 代入時の
    /// 再帰呼び出しを防ぐ。
    /// </remarks>
    private async void MonthDatePicker_SelectedDateChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        // コード側からの代入をスキップ
        if (_updatingDatePicker)
        {
            return;
        }

        // null チェック
        if (monthDatePicker.SelectedDate is null)
        {
            return;
        }

        // 選択された日付が属する月の初日を対象月に
        var selected = monthDatePicker.SelectedDate.Value;
        _currentMonth = new DateTimeOffset(
            selected.Year,
            selected.Month,
            1,
            0, 0, 0,
            _currentMonth.Offset);

        await RefreshAsync();
    }

}