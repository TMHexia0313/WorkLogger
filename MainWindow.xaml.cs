using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using WorkLogger.Models;
using WorkLogger.Services;
using WorkLogger.ViewModels;   // ← ★追加


namespace WorkLogger;

/// <summary>
/// メインウィンドウ。
/// </summary>
/// <remarks>
/// <para>
/// S6 実装中: サービス初期化 + 状態機械との接続。
/// </para>
/// <para>
/// サービスの初期化は Loaded イベントで非同期実行する。
/// コンストラクタは同期処理のみ (async にできない制約) で、
/// UI 描画準備完了後に初期化を走らせる設計。
/// </para>
/// </remarks>
public partial class MainWindow : Window
{
    // ─── サービス層（Loaded イベントで初期化） ───

    /// <summary>アプリケーション設定。</summary>
    private AppConfig? _config;

    /// <summary>ストレージサービス (JSONL 永続化)。</summary>
    private JsonLinesStorage? _storage;

    /// <summary>プロジェクトマスタリポジトリ。</summary>
    private ProjectRepository? _projectRepo;

    /// <summary>状態機械 (業務・作業の状態管理)。</summary>
    private TimeTracker? _tracker;

    private RecoveryService? _recoveryService;
    /// <summary>プロジェクトマスタ一覧 (作業開始ダイアログで使用予定)。</summary>
    private IReadOnlyList<ProjectMaster> _projects = Array.Empty<ProjectMaster>();

    private SummaryService? _summaryService;   // ← ★ 追加

    private CurrentEntryJsonStorage? _currentEntryStorage;


    // ─── UI 更新用タイマー ───

    /// <summary>
    /// 経過時間の表示を 1 秒ごとに更新するタイマー。
    /// Ready/Recording 状態でのみ動作する。
    /// </summary>
    private DispatcherTimer? _elapsedTimer;


    public MainWindow()
    {
        InitializeComponent();

        // Loaded イベントに初期化ハンドラを登録
        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    /// <summary>
    /// Window 描画準備完了後に非同期初期化を実行する。
    /// </summary>
    /// <remarks>
    /// async void はイベントハンドラなので許容 (LEARNING.md Day 3 参照)。
    /// 例外は catch して MessageBox でユーザーに提示する。
    /// </remarks>
    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {

        System.Diagnostics.Debug.WriteLine(
                $"[MainWindow] MainWindow_Loaded 呼び出し ({DateTimeOffset.Now:HH:mm:ss.fff})");
        Loaded -= MainWindow_Loaded;

        try
        {
            // 1. 設定読み込み
            var configLoader = new AppConfigLoader();
            _config = await configLoader.LoadAsync();

            // 2. ストレージ初期化 (dataDirectory を config から)
            _storage = new JsonLinesStorage(_config.DataDirectory);

            // 3. プロジェクトマスタ読み込み
            _projectRepo = new ProjectRepository(_config.DataDirectory);
            _projects = await _projectRepo.LoadAllAsync();

            // 4. 状態機械初期化
            _currentEntryStorage = new CurrentEntryJsonStorage(_config.DataDirectory);
            _tracker = new TimeTracker(_storage, _currentEntryStorage);
            _recoveryService = new RecoveryService(_storage, _currentEntryStorage, _tracker);


            // ★ 追加: SummaryService 初期化
            _summaryService = new SummaryService(_storage, _projectRepo);


            //await CheckAndHandleRecoveryAsync();

            // タイマー初期化 (Start/Stop は UpdateStateDisplay で制御)
            _elapsedTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _elapsedTimer.Tick += ElapsedTimer_Tick;


            // ★ 起動時リカバリチェック (S9-5c)
            await CheckAndHandleRecoveryAsync();


            // ★ 新規: 深夜跨ぎチェック (Restore された場合のみ)
            await CheckAndHandleBusinessDayCrossoverAsync();

            // 5. 履歴表示 (S6-6 で実データ版に置き換え予定)
            await LoadTodayHistoryAsync();
            UpdateStateDisplay();

            // 初期化成功のフィードバック (デバッグ用、後で削除)
            System.Diagnostics.Debug.WriteLine(
                $"[MainWindow] 初期化完了: State={_tracker.State}, Projects={_projects.Count}件");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"アプリの初期化に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}\n\n" +
                $"詳細:\n{ex.StackTrace}",
                "初期化エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 今日の履歴を JSONL から読み込んで表示する。
    /// </summary>
    /// <remarks>
    /// Loaded 時 + 作業終了時 + 業務終了時に呼ばれる (予測 1 の判断)。
    /// Work エントリのみを表示対象とする (予測 3: BusinessStart は集計用)。
    /// </remarks>
    private async Task LoadTodayHistoryAsync()
    {
        if (_storage is null)
        {
            return;
        }

        try
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var entries = await _storage.ReadByBusinessDateAsync(today);

            // Work エントリのみを DisplayItem に変換
            var displayItems = entries
                .Where(e => e.Type == EntryType.Work && e.EndTime is not null)
                .Select(e => new HistoryDisplayItem
                {
                    TimeRange = FormatTimeRange(e.StartTime, e.EndTime!.Value),
                    Duration = FormatDuration(e.Duration),
                    Description = e.Description ?? "(内容なし)",
                    ProjectAndActivity = FormatProjectAndActivity(e.ProjectId, e.ActivityCategory)
                })
                .ToList();

            historyList.ItemsSource = displayItems;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"履歴の読み込みに失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// 時刻範囲を "HH:mm-HH:mm" 形式で整形する。
    /// </summary>
    private static string FormatTimeRange(DateTimeOffset start, DateTimeOffset end)
    {
        return $"{start:HH:mm}-{end:HH:mm}";
    }

    /// <summary>
    /// 経過時間を "(X.Xh)" 形式で整形する。
    /// </summary>
    private static string FormatDuration(TimeSpan? duration)
    {
        if (duration is null)
        {
            return "(不明)";
        }
        return $"({duration.Value.TotalHours:F1}h)";
    }

    /// <summary>
    /// プロジェクトIDと作業分類を "[プロジェクト名] / [作業分類]" 形式で整形する。
    /// </summary>
    private string FormatProjectAndActivity(string? projectId, string? activityCategory)
    {
        var projectName = _projects
            .FirstOrDefault(p => p.Id == projectId)?.DisplayName
            ?? projectId ?? "(不明)";
        return $"[{projectName}] / [{activityCategory ?? "(不明)"}]";
    }

    /// <summary>
    /// TimeTracker の状態に応じて Row 0 (状態表示) と Row 1 (ボタン) を切り替える。
    /// タイマーの Start/Stop も状態に応じて制御する。
    /// </summary>
    private void UpdateStateDisplay()
    {
        if (_tracker is null)
        {
            return;
        }

        // まず全部非表示（状態表示）
        idleStatusGroup.Visibility = Visibility.Collapsed;
        readyStatusGroup.Visibility = Visibility.Collapsed;
        recordingStatusGroup.Visibility = Visibility.Collapsed;

        // まず全部非表示（ボタン）
        idleButtonGroup.Visibility = Visibility.Collapsed;
        readyButtonGroup.Visibility = Visibility.Collapsed;
        recordingButtonGroup.Visibility = Visibility.Collapsed;

        // 状態に応じて 1 つだけ表示
        switch (_tracker.State)
        {
            case TrackerState.Idle:
                idleStatusGroup.Visibility = Visibility.Visible;
                idleButtonGroup.Visibility = Visibility.Visible;
                break;

            case TrackerState.Ready:
                readyStatusGroup.Visibility = Visibility.Visible;
                readyButtonGroup.Visibility = Visibility.Visible;
                UpdateBusinessInfo(readyBusinessInfoText);
                break;

            case TrackerState.Recording:
                recordingStatusGroup.Visibility = Visibility.Visible;
                recordingButtonGroup.Visibility = Visibility.Visible;
                UpdateBusinessInfo(recordingBusinessInfoText);
                UpdateWorkInfo();
                break;
        }

        // ─── タイマー制御 (状態に応じて Start/Stop) ───
        // 予測 1 で議論した「状態遷移の副作用としてタイマー制御」を UpdateStateDisplay に集約
        if (_tracker.State == TrackerState.Idle)
        {
            _elapsedTimer?.Stop();
        }
        else
        {
            _elapsedTimer?.Start();
        }
    }

    /// <summary>
    /// 業務情報 (開始時刻, 経過時間) を更新する。
    /// </summary>
    private void UpdateBusinessInfo(System.Windows.Controls.TextBlock target)
    {
        if (_tracker?.CurrentBusinessEntry is null)
        {
            return;
        }

        var start = _tracker.CurrentBusinessEntry.StartTime;
        var elapsed = DateTimeOffset.Now - start;
        target.Text = $"業務中 (開始: {start:HH:mm}, {(int)elapsed.TotalHours}h {elapsed.Minutes}m)";
    }

    /// <summary>
    /// 現在の作業情報 (作業内容, プロジェクト, 経過時間) を更新する。
    /// </summary>
    private void UpdateWorkInfo()
    {
        if (_tracker?.CurrentWorkEntry is null)
        {
            return;
        }

        var work = _tracker.CurrentWorkEntry;
        recordingTaskDescriptionText.Text = $"作業中: {work.Description}";

        // プロジェクト名と作業分類を表示
        var projectName = _projects
            .FirstOrDefault(p => p.Id == work.ProjectId)?.DisplayName
            ?? work.ProjectId ?? "(不明)";
        recordingProjectActivityText.Text = $"[{projectName}] / [{work.ActivityCategory ?? "(不明)"}]";

        // 経過時間
        var elapsed = DateTimeOffset.Now - work.StartTime;
        recordingElapsedText.Text = $"経過: {elapsed:hh\\:mm\\:ss}";
    }

    /// <summary>
    /// 「業務開始」ボタン押下時のハンドラ。
    /// </summary>
    private async void StartBusinessButton_Click(object sender, RoutedEventArgs e)
    {
        if (_tracker is null)
        {
            return;  // 初期化前は何もしない
        }

        try
        {
            await _tracker.StartBusinessAsync();
            UpdateStateDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"業務開始に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 「作業開始」ボタン押下時のハンドラ (Ready → Recording)。
    /// </summary>
    /// <remarks>
    /// S7 で作業開始ダイアログを実装するまでは、
    /// 暫定的にハードコード値で作業を開始する。
    /// </remarks>
    private async void StartTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (_tracker is null || _projects is null || _projects.Count == 0)
        {
            MessageBox.Show(
                "プロジェクトマスタが読み込まれていません。",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        try
        {
            // ★ Phase 2.3-3: MVVM 化に伴い、ViewModel 経由で Dialog を生成
            var viewModel = new TaskStartViewModel(_projects);
            var dialog = new TaskStartDialog(viewModel)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            // ★ Phase 2.3-3: 結果取得は ViewModel 経由
            await _tracker.StartTaskAsync(
                description: dialog.ViewModel.OutputDescription,
                projectId: dialog.ViewModel.SelectedProjectId,
                activityCategory: dialog.ViewModel.SelectedActivityCategory,
                redmineIssueId: dialog.ViewModel.OutputRedmineIssueId,
                notes: dialog.ViewModel.OutputNotes);

            UpdateStateDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"作業開始に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 「作業終了」ボタン押下時のハンドラ (Recording → Ready)。
    /// </summary>
    private async void EndTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (_tracker is null)
        {
            return;
        }

        try
        {
            await _tracker.EndTaskAsync();
            await LoadTodayHistoryAsync();
            UpdateStateDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"作業終了に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 「業務終了」ボタン押下時のハンドラ (Ready or Recording → Idle)。
    /// </summary>
    /// <remarks>
    /// Recording 状態から呼ばれた場合、TimeTracker が EndTask を連鎖実行する (ADR-0021)。
    /// </remarks>
    private async void EndBusinessButton_Click(object sender, RoutedEventArgs e)
    {
        if (_tracker is null)
        {
            return;
        }

        try
        {
            await _tracker.EndBusinessAsync();
            await LoadTodayHistoryAsync();
            UpdateStateDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"業務終了に失敗しました。\n\n" +
                $"種類: {ex.GetType().Name}\n" +
                $"メッセージ: {ex.Message}",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Window Closed 時のクリーンアップ。
    /// </summary>
    /// <remarks>
    /// DispatcherTimer を停止しないと、Window 破棄後もタイマーが残りリークする。
    /// </remarks>
    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _elapsedTimer?.Stop();
    }
    /// <summary>
    /// DispatcherTimer の Tick イベントハンドラ (1 秒ごとに実行)。
    /// </summary>
    /// <remarks>
    /// UI スレッドで実行されるため、UI 要素の更新が安全に行える。
    /// UpdateStateDisplay() を丸ごと呼ぶ実装 (予測 2/3 参照: 現在のスケールでは十分軽い)。
    /// </remarks>
    private void ElapsedTimer_Tick(object? sender, EventArgs e)
    {
        UpdateStateDisplay();
    }

    /// <summary>
    /// 起動時に current.json をチェックし、未終了エントリがあればリカバリダイアログを表示する。
    /// </summary>
    private async Task CheckAndHandleRecoveryAsync()
    {
        if (_currentEntryStorage is null || _recoveryService is null)
        {
            return;
        }

        // current.json を読み込み
        var state = await _currentEntryStorage.LoadAsync();

        // ファイルなし or 空状態なら通常起動
        if (state is null || !state.HasUnfinishedEntry)
        {
            // 空 state ファイルが残ってた場合は削除
            if (state is not null)
            {
                await _currentEntryStorage.ClearAsync();
            }
            return;
        }
        // 未終了エントリあり: リカバリダイアログ表示
        var viewModel = new RecoveryViewModel(
            businessInfo: FormatBusinessInfo(state),
            workInfo: FormatWorkInfo(state),
            savedAt: FormatSavedAt(state));

        var dialog = new RecoveryDialog(viewModel)
        {
            Owner = this
        };

        var result = dialog.ShowDialog();

        if (result != true)
        {
            // キャンセルされた: current.json はそのまま、Idle 状態で起動

            System.Diagnostics.Debug.WriteLine(
                    "[MainWindow] 想定外: リカバリダイアログが true 以外で閉じられました");

            return;
        }

        // ユーザーの選択に応じたリカバリ処理を実行
        // Phase 2.3-4: 結果取得は ViewModel 経由
        await _recoveryService.ExecuteAsync(state, dialog.ViewModel.SelectedChoice);

    }

    /// <summary>
    /// 業務日跨ぎを検出し、BusinessDayDialog を表示して処理する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// このメソッドは <see cref="CheckAndHandleRecoveryAsync"/> の後に呼ばれる想定。
    /// リカバリで Restore が選択された場合のみ TimeTracker が Ready/Recording 状態になっており、
    /// その状態で業務日跨ぎが発生していれば BusinessDayDialog を表示する。
    /// </para>
    /// </remarks>
    private async Task CheckAndHandleBusinessDayCrossoverAsync()
    {
        if (_currentEntryStorage is null || _recoveryService is null || _config is null || _tracker is null)
        {
            return;
        }

        // TimeTracker が Idle なら判定不要 (リカバリで業務終了扱いになった or 未終了エントリなし)
        if (_tracker.State == TrackerState.Idle)
        {
            return;
        }

        // current.json を再読み込み (Restore で削除されてないはず)
        var state = await _currentEntryStorage.LoadAsync();
        if (state is null || state.BusinessEntry is null)
        {
            return;
        }

        // 深夜跨ぎ判定
        if (!_recoveryService.IsBusinessDayCrossover(state, _config.BusinessDayCutoffHour))
        {
            return;  // 跨ぎなし、通常起動
        }

        // 業務日跨ぎ発生、BusinessDayDialog 表示
        var currentBusinessDate = BusinessDayCalculator.CalcCurrentBusinessDate(
            DateTimeOffset.Now,
            _config.BusinessDayCutoffHour);


        // ★ Phase 2.3-5: ViewModel 経由で Dialog を生成
        var viewModel = new BusinessDayViewModel(
            previousBusinessDate: FormatPreviousBusinessDate(state.BusinessEntry),
            businessStart: FormatBusinessStart(state.BusinessEntry),
            savedAt: FormatBusinessDaySavedAt(state.SavedAt),
            currentBusinessDate: FormatCurrentBusinessDate(currentBusinessDate));


        var dialog = new BusinessDayDialog(viewModel)
        {
            Owner = this
        };

        var result = dialog.ShowDialog();
        if (result != true)
        {
            // × ブロック済みなので通常ここには来ない
            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] BusinessDayDialog が想定外に閉じられました");
            return;
        }

        // 選択された処理を実行
        await _recoveryService.HandleBusinessDayCrossoverAsync(state, dialog.ViewModel.SelectedChoice);

    }


    /// <summary>
    /// 「集計を表示」メニュー項目クリック時のハンドラ (Phase 2.2 段階 2)。
    /// </summary>
    private void ShowSummaryMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_summaryService is null || _storage is null || _projectRepo is null)
        {
            MessageBox.Show(
                "サービスが初期化されていません。",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        // ExcelExportService をここで生成 (SummaryWindow 起動時のみ必要)
        var excelExportService = new ExcelExportService(_projectRepo);


        // ★ Phase 2.3-6: MVVM 化に伴い、ViewModel 経由で Window を生成
        var summaryViewModel = new SummaryViewModel(
            _summaryService,
            _storage,
            excelExportService);


        var summaryWindow = new SummaryWindow(summaryViewModel)
        {
            Owner = this
        };
        summaryWindow.ShowDialog();
    }

    /// <summary>
    /// 「終了」メニュー項目クリック時のハンドラ。
    /// </summary>
    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
    /// <summary>
    /// リカバリダイアログ用の業務情報表示文字列を生成する (Phase 2.3-4)。
    /// </summary>
    private static string FormatBusinessInfo(CurrentEntryState state)
    {
        if (state.BusinessEntry is null)
        {
            return "業務: (なし)";
        }

        var start = state.BusinessEntry.StartTime;
        return $"業務: {start:yyyy-MM-dd HH:mm} 開始";
    }

    /// <summary>
    /// リカバリダイアログ用の作業情報表示文字列を生成する (Phase 2.3-4)。
    /// </summary>
    private static string FormatWorkInfo(CurrentEntryState state)
    {
        if (state.WorkEntry is null)
        {
            return "作業: (なし)";
        }

        var work = state.WorkEntry;
        return $"作業: {work.Description} ({work.StartTime:HH:mm} 開始)";
    }

    /// <summary>
    /// リカバリダイアログ用の最終保存時刻表示文字列を生成する (Phase 2.3-4)。
    /// </summary>
    private static string FormatSavedAt(CurrentEntryState state)
    {
        return $"最終保存: {state.SavedAt:yyyy-MM-dd HH:mm:ss}";
    }

    /// <summary>
    /// 業務日跨ぎダイアログ用の前回業務日の表示文字列を生成する (Phase 2.3-5)。
    /// </summary>
    private static string FormatPreviousBusinessDate(WorkEntry? businessEntry)
    {
        if (businessEntry is null)
        {
            return "前回の業務日: (なし)";
        }

        return $"前回の業務日: {businessEntry.BusinessDate:yyyy-MM-dd}";
    }

    /// <summary>
    /// 業務日跨ぎダイアログ用の業務開始時刻の表示文字列を生成する (Phase 2.3-5)。
    /// </summary>
    private static string FormatBusinessStart(WorkEntry? businessEntry)
    {
        if (businessEntry is null)
        {
            return "業務開始: (なし)";
        }

        return $"業務開始: {businessEntry.StartTime:HH:mm}";
    }

    /// <summary>
    /// 業務日跨ぎダイアログ用の最終保存時刻の表示文字列を生成する (Phase 2.3-5)。
    /// </summary>
    private static string FormatBusinessDaySavedAt(DateTimeOffset savedAt)
    {
        return $"最終保存: {savedAt:yyyy-MM-dd HH:mm:ss}";
    }

    /// <summary>
    /// 業務日跨ぎダイアログ用の現在業務日の表示文字列を生成する (Phase 2.3-5)。
    /// </summary>
    private static string FormatCurrentBusinessDate(DateOnly currentBusinessDate)
    {
        return $"現在の業務日: {currentBusinessDate:yyyy-MM-dd}";
    }

}