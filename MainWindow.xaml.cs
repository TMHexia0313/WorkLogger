using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using WorkLogger.Models;
using WorkLogger.Services;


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

        // ★ S9-6: BusinessDayCalculator の動作確認 (次回セッションで削除予定)
        TestBusinessDayCalculator();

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

            //await CheckAndHandleRecoveryAsync();

            // タイマー初期化 (Start/Stop は UpdateStateDisplay で制御)
            _elapsedTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _elapsedTimer.Tick += ElapsedTimer_Tick;


            // ★ 起動時リカバリチェック (S9-5c)
            await CheckAndHandleRecoveryAsync();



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
        if (_tracker is null)
        {
            return;
        }

        try
        {
            // ダイアログを開いて入力を取得
            var dialog = new TaskStartDialog(_projects)
            {
                Owner = this
            };

            var result = dialog.ShowDialog();
            if (result != true)
            {
                // キャンセル or 閉じられた
                return;
            }

            // ★ ダイアログの入力値を TimeTracker に渡す
            await _tracker.StartTaskAsync(
                description: dialog.InputDescription,
                projectId: dialog.SelectedProjectId,
                activityCategory: dialog.SelectedActivityCategory,
                redmineIssueId: dialog.InputRedmineIssueId,
                notes: dialog.InputNotes);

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
        var dialog = new RecoveryDialog(state)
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
        await _recoveryService.ExecuteAsync(state, dialog.SelectedChoice);

    }

    /// <summary>
    /// BusinessDayCalculator の動作確認 (S9-6a、動作確認後に削除予定)。
    /// </summary>
    /// <remarks>
    /// 6 パターンをテストして "出力" ウィンドウに結果を表示する。
    /// 全項目 ✓ ならロジック正常。
    /// </remarks>
    private void TestBusinessDayCalculator()
    {
        var testCases = new[]
        {
        (Now: new DateTimeOffset(2026, 7, 6,  9,  0, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-06"),
        (Now: new DateTimeOffset(2026, 7, 6, 23,  0, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-06"),
        (Now: new DateTimeOffset(2026, 7, 7,  0, 30, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-06"),
        (Now: new DateTimeOffset(2026, 7, 7,  4, 59, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-06"),
        (Now: new DateTimeOffset(2026, 7, 7,  5,  0, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-07"),
        (Now: new DateTimeOffset(2026, 7, 7,  9,  0, 0, TimeSpan.FromHours(9)), Cutoff: 5, Expected: "2026-07-07"),
    };

        System.Diagnostics.Debug.WriteLine("[BusinessDayCalculator] テスト開始");
        int passCount = 0;
        int failCount = 0;

        foreach (var (now, cutoff, expected) in testCases)
        {
            var actual = Services.BusinessDayCalculator.CalcCurrentBusinessDate(now, cutoff);
            var actualStr = actual.ToString("yyyy-MM-dd");
            var isPass = actualStr == expected;
            var mark = isPass ? "✓" : "✗";

            if (isPass) passCount++;
            else failCount++;

            System.Diagnostics.Debug.WriteLine(
                $"[BusinessDayCalculator] {mark} Now={now:yyyy-MM-dd HH:mm}, Cutoff={cutoff}h → {actualStr} (期待: {expected})");
        }

        System.Diagnostics.Debug.WriteLine(
            $"[BusinessDayCalculator] テスト完了: 成功 {passCount} / 失敗 {failCount}");

        // 深夜跨ぎ判定のテスト
        System.Diagnostics.Debug.WriteLine("[BusinessDayCalculator] 深夜跨ぎ判定テスト");
        var crossoverCases = new[]
        {
        (Previous: new DateOnly(2026, 7, 6), Now: new DateTimeOffset(2026, 7, 6, 23,  0, 0, TimeSpan.FromHours(9)), Expected: false, Comment: "同日、跨ぎなし"),
        (Previous: new DateOnly(2026, 7, 6), Now: new DateTimeOffset(2026, 7, 7,  3,  0, 0, TimeSpan.FromHours(9)), Expected: false, Comment: "深夜 (cutoff 前)、跨ぎなし"),
        (Previous: new DateOnly(2026, 7, 6), Now: new DateTimeOffset(2026, 7, 7,  9,  0, 0, TimeSpan.FromHours(9)), Expected: true,  Comment: "翌朝、跨ぎ発生"),
    };

        foreach (var (previous, now, expected, comment) in crossoverCases)
        {
            var actual = Services.BusinessDayCalculator.IsBusinessDayCrossover(previous, now, 5);
            var mark = actual == expected ? "✓" : "✗";
            System.Diagnostics.Debug.WriteLine(
                $"[BusinessDayCalculator] {mark} Previous={previous}, Now={now:yyyy-MM-dd HH:mm} → Crossover={actual} ({comment})");
        }
    }

}