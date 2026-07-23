using System.Collections.ObjectModel;
using System.Diagnostics;  // Process.Start 用
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// SummaryWindow の ViewModel (Phase 2.3-6)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 2.2 段階 2 と 3 のコードビハインドを MVVM 化。
/// 月次集計の表示、月切り替え、Excel エクスポートを担当する。
/// </para>
/// <para>
/// Phase 2.3-3〜5 の Dialog と違い、以下の新概念を導入:
/// - ObservableCollection<T> による動的コレクション
/// - DataGrid の ItemsSource / SelectedItem Binding
/// - IAsyncRelayCommand による async メソッドの Command 化
/// </para>
/// </remarks>
public partial class SummaryViewModel : ObservableObject
{
    private readonly ISummaryService _summaryService;
    private readonly IStorageService _storage;
    private readonly IExcelExportService _excelExportService;

    // ─── 月選択 ───

    /// <summary>
    /// 選択されている日付 (DatePicker の Binding 対象)。
    /// 月切り替えボタンでもこの値を更新する。
    /// </summary>
    [ObservableProperty]
    private DateTime _selectedDate = DateTime.Today;

    // ─── サマリ結果 (SummaryResult を丸ごと保持、予測 2 の B) ───

    /// <summary>
    /// 現在表示中の集計結果。
    /// XAML では {Binding CurrentSummary.TotalWorkHours} 等で各値を参照する。
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    [NotifyCanExecuteChangedFor(nameof(ExportExcelCommand))]
    private SummaryResult? _currentSummary;

    /// <summary>集計結果が読み込まれているか。</summary>
    public bool HasSummary => CurrentSummary is not null;

    // ─── プロジェクト別 (ObservableCollection、新概念 1) ───

    /// <summary>
    /// プロジェクト別集計。DataGrid の ItemsSource として Binding。
    /// 月切り替え時に Clear + Add で更新すると UI が自動追従する
    /// (INotifyCollectionChanged の効果)。
    /// </summary>
    public ObservableCollection<ProjectSummary> ProjectSummaries { get; } = new();

    // ─── 週次ビュー (ADR-0043) ───
    public ObservableCollection<WeeklySummary> WeeklySummaries { get; } = new();

    // ─── 前月比 (ADR-0043) ───
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasComparison))]
    private MonthComparison? _totalComparison;

    public ObservableCollection<MonthComparison> ProjectComparisons { get; } = new();

    /// <summary>前月比が算出済みか。</summary>
    public bool HasComparison => TotalComparison is not null;

    // ─── マスター・ディテール (Phase 2.3-3 の応用) ───

    /// <summary>
    /// 上の DataGrid で選択されたプロジェクト。
    /// 変更されると SelectedProjectActivities が自動再計算される。
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedProjectActivities))]
    private ProjectSummary? _selectedProjectSummary;

    /// <summary>
    /// 選択されたプロジェクトの作業分類別内訳 (計算プロパティ)。
    /// 下の DataGrid の ItemsSource として Binding。
    /// </summary>
    public IReadOnlyList<ActivitySummary> SelectedProjectActivities =>
        SelectedProjectSummary?.ActivitySummaries ?? Array.Empty<ActivitySummary>();

    // ─── View への通知イベント (Excel エクスポート後のファイル起動) ───

    /// <summary>
    /// Excel エクスポート時、View に「保存先を選んで」と要求。
    /// 引数はデフォルトファイル名、戻り値はユーザーが選んだフルパス (キャンセルなら null)。
    /// </summary>
    public event Func<string, string?>? RequestSaveFileName;

    /// <summary>
    /// Excel エクスポート完了時、View に「ファイルを開くか?」の確認を要求。
    /// bool 引数は "はい" ならファイルを開く。
    /// </summary>
    public event Func<string, bool>? RequestOpenFile;

    // ─── コンストラクタ ───

    public SummaryViewModel(
        ISummaryService summaryService,
        IStorageService storage,
        IExcelExportService excelExportService)
    {
        _summaryService = summaryService;
        _storage = storage;
        _excelExportService = excelExportService;
    }

    // ─── コマンド ───

    /// <summary>
    /// 選択された月の集計を実行する (async Command)。
    /// </summary>
    [RelayCommand]
    private async Task LoadMonthAsync()
    {
        // 選択された月から from/to を計算
        var year = SelectedDate.Year;
        var month = SelectedDate.Month;
        var from = new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.FromHours(9));
        var to = from.AddMonths(1).AddSeconds(-1);

        // 集計実行
        var summary = await _summaryService.SummarizeAsync(from, to);
        CurrentSummary = summary;

        // ObservableCollection を Clear + Add で更新
        ProjectSummaries.Clear();
        foreach (var project in summary.ProjectSummaries)
        {
            ProjectSummaries.Add(project);
        }

        // 選択解除 (マスター・ディテールをリセット)
        SelectedProjectSummary = null;

        // ─── 週次ビュー (ADR-0043) ───
        var weeks = await _summaryService.SummarizeWeeklyAsync(year, month);
        WeeklySummaries.Clear();
        foreach (var w in weeks) WeeklySummaries.Add(w);

        // ─── 前月比 (ADR-0043) ───
        var comparison = await _summaryService.CompareWithPreviousMonthAsync(year, month);
        TotalComparison = comparison.Total;
        ProjectComparisons.Clear();
        foreach (var c in comparison.ByProject) ProjectComparisons.Add(c);
    }

    /// <summary>前月へ移動して再集計。</summary>
    [RelayCommand]
    private async Task GoToPreviousMonthAsync()
    {
        SelectedDate = SelectedDate.AddMonths(-1);
        await LoadMonthAsync();
    }

    /// <summary>今月に戻して再集計。</summary>
    [RelayCommand]
    private async Task GoToCurrentMonthAsync()
    {
        SelectedDate = DateTime.Today;
        await LoadMonthAsync();
    }

    /// <summary>次月へ移動して再集計。</summary>
    [RelayCommand]
    private async Task GoToNextMonthAsync()
    {
        SelectedDate = SelectedDate.AddMonths(1);
        await LoadMonthAsync();
    }


    /// <summary>
    /// Excel エクスポートを実行する (Phase 2.2 段階 3 の機能を MVVM 化)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 疎結合設計:
    /// - SaveFileDialog は View 側で表示 (RequestSaveFileName イベント経由)
    /// - 完了後の "ファイルを開くか" 確認も View 経由 (RequestOpenFile イベント)
    /// </para>
    /// </remarks>
    [RelayCommand(CanExecute = nameof(CanExportExcel))]
    private async Task ExportExcelAsync()
    {
        if (CurrentSummary is null) return;

        // 1. デフォルトファイル名を作成し、View に「保存先を選んで」と依頼
        var defaultFileName = $"WorkLogger_Summary_{SelectedDate:yyyyMM}.xlsx";
        var filePath = RequestSaveFileName?.Invoke(defaultFileName);

        // ユーザーがキャンセルした場合
        if (string.IsNullOrEmpty(filePath))
        {
            return;
        }

        // 2. Work エントリを取得 (Excel の詳細シート用)
        var workEntries = new List<WorkEntry>();
        var currentDate = DateOnly.FromDateTime(CurrentSummary.PeriodFrom.DateTime);
        var endDate = DateOnly.FromDateTime(CurrentSummary.PeriodTo.DateTime);
        while (currentDate <= endDate)
        {
            var dayEntries = await _storage.ReadByBusinessDateAsync(currentDate);
            workEntries.AddRange(dayEntries);
            currentDate = currentDate.AddDays(1);
        }

        // 3. Excel エクスポート実行
        await _excelExportService.ExportAsync(CurrentSummary, workEntries, filePath);

        // 4. View に「ファイルを開くか?」の確認を依頼
        var shouldOpen = RequestOpenFile?.Invoke(filePath) ?? false;
        if (shouldOpen)
        {
            // ファイルを既定のアプリで開く (View の関心事だが、シンプルなのでここで実行)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
        }
    }

    /// <summary>
    /// SelectedDate プロパティ変更時の自動処理 (Source Generator の拡張ポイント)。
    /// DatePicker で日付が変更されたら、自動的にその月の集計を実行する。
    /// </summary>
    /// <param name="oldValue">変更前の値。</param>
    /// <param name="newValue">変更後の値。</param>
    /// <remarks>
    /// <para>
    /// 月切り替えボタン (GoToXxxMonthCommand) 経由の場合は、
    /// それぞれのメソッド内で LoadMonthAsync を呼んでいるため、
    /// ここでの二重実行を避けるため月が同じ場合はスキップ...
    /// と言いたいところだが、GoToXxxMonthCommand は SelectedDate を変えてから
    /// LoadMonthAsync を呼ぶため、この partial method が先に実行されてしまう。
    /// </para>
    /// <para>
    /// Phase 2.3-6 では「二重実行を許容」する簡易実装。
    /// 集計は数百ミリ秒レベルで再実行しても実害なし。
    /// Phase 3 以降でフラグ制御を検討可能。
    /// </para>
    /// </remarks>
    partial void OnSelectedDateChanged(DateTime oldValue, DateTime newValue)
    {
        // 月が変わった場合のみ再集計 (日付だけ変わったスキップ)
        if (oldValue.Year == newValue.Year && oldValue.Month == newValue.Month)
        {
            return;
        }

        // Fire and forget (async void 相当だが、Task を discard する形)
        _ = LoadMonthAsync();
    }


    /// <summary>Excel エクスポートが可能か (集計結果があるか)。</summary>
    private bool CanExportExcel() => HasSummary;
}