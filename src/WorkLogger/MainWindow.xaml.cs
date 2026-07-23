using System.Windows;
using WorkLogger.Models;
using WorkLogger.Services;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// メインウィンドウ (Phase 2.3-7 で MVVM 化、Phase 2.3 の集大成)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 から積み上げた 610 行のコードビハインドを MVVM 化。
/// UI ロジックは <see cref="MainViewModel"/> に集約。
/// </para>
/// <para>
/// このコードビハインドの責務:
/// - サービス初期化 (Loaded)
/// - ViewModel 生成 + DataContext 設定
/// - ダイアログ表示 (RequestStartTaskDialog イベント経由)
/// - 起動時リカバリ + 業務日跨ぎチェック
/// - メニュー (集計/終了)
/// - Closed 時のクリーンアップ
/// </para>
/// </remarks>
public partial class MainWindow : Window
{
    private AppConfig? _config;
    private JsonLinesStorage? _storage;
    private ProjectRepository? _projectRepo;
    private TimeTracker? _tracker;
    private RecoveryService? _recoveryService;
    private SummaryService? _summaryService;
    private CurrentEntryJsonStorage? _currentEntryStorage;
    private IReadOnlyList<ProjectMaster> _projects = Array.Empty<ProjectMaster>();
    private RedmineClientFactory? _redmineClientFactory;

    private MainViewModel? _viewModel;
    private Hardcodet.Wpf.TaskbarNotification.TaskbarIcon? _trayIcon;
    private bool _isExit = false;  // 完全終了フラグ (× 格納 vs 終了の判別)
    private HotKeyManager? _hotKeyManager;
    private IdleMonitor? _idleMonitor;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Closed += MainWindow_Closed;

        var version = System.Reflection.Assembly
            .GetExecutingAssembly().GetName().Version;
        Title = $"WorkLogger v{version?.Major}.{version?.Minor}.{version?.Build}";
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // 1. 設定読み込み (config は exe直下/conf に統一、旧位置から移行 ADR-0041)
            var exeDir = AppContext.BaseDirectory;
            var confDir = System.IO.Path.Combine(exeDir, "conf");
            var configLoader = new AppConfigLoader(exeDir, new RedmineCredentialStore(exeDir));   // 内部で conf/ を見る & 旧位置移行
            _config = await configLoader.LoadAsync();

            // DataDirectory を絶対パス化 (logs / current.json 用)
            var dataDir = System.IO.Path.IsPathRooted(_config.DataDirectory)
                ? _config.DataDirectory
                : System.IO.Path.Combine(exeDir, _config.DataDirectory);

            // 2. サービス初期化
            _redmineClientFactory = new RedmineClientFactory();
            _storage = new JsonLinesStorage(_config.LogsDirectory);
            _projectRepo = new ProjectRepository(confDir, dataDir);  // conf基準+旧data移行元
            _projects = await _projectRepo.LoadAllAsync();
            _currentEntryStorage = new CurrentEntryJsonStorage(_config.DataDirectory);
            _tracker = new TimeTracker(_storage, _currentEntryStorage);
            _recoveryService = new RecoveryService(_storage, _currentEntryStorage, _tracker);
            _summaryService = new SummaryService(_storage, _projectRepo);

            // 3. ViewModel 生成 + DataContext 設定
            _viewModel = new MainViewModel(_tracker, _storage, _projectRepo);
            _viewModel.SetProjects(_projects);
            DataContext = _viewModel;

            // 4. ViewModel からのダイアログ表示要求を購読
            _viewModel.RequestStartTaskDialog += HandleRequestStartTaskDialog;
            _viewModel.RequestShowError += HandleRequestShowError;
            _viewModel.RequestShowWarning += HandleRequestShowWarning;

            // 5. 起動時リカバリチェック
            await CheckAndHandleRecoveryAsync();

            // 6. 深夜跨ぎチェック (Restore された場合のみ)
            await CheckAndHandleBusinessDayCrossoverAsync();

            // 7. ViewModel に状態同期 + 履歴読み込み
            _viewModel.SyncFromTracker();
            await _viewModel.RefreshHistoryAsync();

            System.Diagnostics.Debug.WriteLine(
                $"[MainWindow] 初期化完了: State={_tracker.State}, Projects={_projects.Count}件");
            InitializeTrayIcon();
            InitializeHotKeys();
            InitializeIdleMonitor();
            // ViewModel の状態変化を IdleMonitor に伝える
            if (_viewModel is not null)
            {
                _viewModel.StateChanged += (state) => _idleMonitor?.NotifyStateChanged(state);
            }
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
    /// ViewModel から作業開始ダイアログの表示要求を受けた時のハンドラ。
    /// TaskStartDialog を表示し、入力結果をタプルで返す (キャンセルなら null)。
    /// </summary>
    private (string desc, string projId, string activity, string? redmine, string? notes)?
        HandleRequestStartTaskDialog()
    {
        var taskViewModel = new TaskStartViewModel(_projects);
        var dialog = new TaskStartDialog(taskViewModel) { Owner = this };

        if (dialog.ShowDialog() != true)
        {
            return null;  // キャンセル
        }

        var vm = dialog.ViewModel;
        return (
            vm.OutputDescription,
            vm.SelectedProjectId,
            vm.OutputActivityCategory,
            vm.OutputRedmineIssueId,
            vm.OutputNotes);
    }

    /// <summary>
    /// ViewModel からエラー表示要求を受けた時のハンドラ。
    /// </summary>
    private void HandleRequestShowError(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>短時間作業の警告表示 (Phase 7 改善)。</summary>
    private void HandleRequestShowWarning(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _viewModel?.StopTimer();
    }

    /// <summary>
    /// ウィンドウを閉じる操作 (× ボタン) の処理 (Phase 4-A)。
    /// </summary>
    /// <remarks>
    /// × ボタンでは終了せず、タスクトレイに格納する (常駐化)。
    /// 完全終了はトレイメニューの「終了」からのみ (_isExit フラグで判別)。
    /// </remarks>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExit)
        {
            // × ボタン: 終了をキャンセルしてトレイに格納
            e.Cancel = true;
            Hide();
        }
        // _isExit = true の場合は通常通り終了 (Closed → StopTimer)
    }

    // ─── 起動時リカバリ (Phase 2.3-4 で MVVM 化済みの Dialog を使用) ───

    private async Task CheckAndHandleRecoveryAsync()
    {
        if (_currentEntryStorage is null || _recoveryService is null)
        {
            return;
        }

        var state = await _currentEntryStorage.LoadAsync();

        if (state is null || !state.HasUnfinishedEntry)
        {
            if (state is not null)
            {
                await _currentEntryStorage.ClearAsync();
            }
            return;
        }

        var viewModel = new RecoveryViewModel(
            businessInfo: FormatBusinessInfo(state),
            workInfo: FormatWorkInfo(state),
            savedAt: FormatSavedAt(state));

        var dialog = new RecoveryDialog(viewModel) { Owner = this };
        var result = dialog.ShowDialog();

        if (result != true)
        {
            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] 想定外: リカバリダイアログが true 以外で閉じられました");
            return;
        }

        await _recoveryService.ExecuteAsync(state, dialog.ViewModel.SelectedChoice);
    }

    private async Task CheckAndHandleBusinessDayCrossoverAsync()
    {
        if (_currentEntryStorage is null || _recoveryService is null || _config is null || _tracker is null)
        {
            return;
        }

        if (_tracker.State == TrackerState.Idle)
        {
            return;
        }

        var state = await _currentEntryStorage.LoadAsync();
        if (state is null || !_recoveryService.IsBusinessDayCrossover(state, _config.BusinessDayCutoffHour))
        {
            return;
        }

        var currentBusinessDate = BusinessDayCalculator.CalcCurrentBusinessDate(
            DateTimeOffset.Now, _config.BusinessDayCutoffHour);

        var viewModel = new BusinessDayViewModel(
            previousBusinessDate: FormatPreviousBusinessDate(state.BusinessEntry),
            businessStart: FormatBusinessStart(state.BusinessEntry),
            savedAt: FormatBusinessDaySavedAt(state.SavedAt),
            currentBusinessDate: FormatCurrentBusinessDate(currentBusinessDate));

        var dialog = new BusinessDayDialog(viewModel) { Owner = this };
        var result = dialog.ShowDialog();

        if (result != true)
        {
            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] BusinessDayDialog が想定外に閉じられました");
            return;
        }

        await _recoveryService.HandleBusinessDayCrossoverAsync(state, dialog.ViewModel.SelectedChoice);
    }

    // ─── メニュー ───

    private void ShowSummaryMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_summaryService is null || _storage is null || _projectRepo is null)
        {
            return;
        }

        var excelExportService = new ExcelExportService(_projectRepo);
        var summaryViewModel = new SummaryViewModel(_summaryService, _storage, excelExportService);
        var summaryWindow = new SummaryWindow(summaryViewModel) { Owner = this };
        summaryWindow.ShowDialog();
    }

    /// <summary>
    /// 「プロジェクト編集」メニュー項目クリック時のハンドラ (Phase 3-B)。
    /// </summary>
    private async void ShowProjectMasterMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_projectRepo is null)
        {
            MessageBox.Show(
                "プロジェクトリポジトリが初期化されていません。",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        // 最新のプロジェクト一覧を読み込み (IsActive 問わず全件)
        var projects = await _projectRepo.LoadAllAsync();

        var viewModel = new ProjectMasterViewModel(projects, _projectRepo);
        var window = new ProjectMasterWindow(viewModel)
        {
            Owner = this
        };

        var result = window.ShowDialog();

        if (result == true)
        {
            // 保存された場合、MainWindow のプロジェクト一覧も更新
            // (次回作業開始時に反映されるよう _projects を再読み込み)
            _projects = await _projectRepo.LoadAllAsync();
            _viewModel?.SetProjects(_projects);

            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] プロジェクトマスタが更新されました");
        }
    }

    /// <summary>
/// 「Redmine から取得」メニュー項目クリック時のハンドラ (Phase 6-D)。
/// </summary>
private async void ShowRedmineImportMenuItem_Click(object sender, RoutedEventArgs e)
{
    if (_projectRepo is null)
    {
        MessageBox.Show(
            "プロジェクトリポジトリが初期化されていません。",
            "エラー",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        return;
    }

    var redmineStore = new RedmineCredentialStore();

    // Redmine 未設定チェック
    if (string.IsNullOrWhiteSpace(_config?.RedmineUrl) || !redmineStore.Exists)
    {
        MessageBox.Show(
            "Redmine 接続情報が未設定です。\n\n" +
            "設定画面で URL と API キーを設定してください。",
            "Redmine 未設定",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        return;
    }

    var viewModel = new RedmineImportViewModel(redmineStore, _projectRepo, _redmineClientFactory!, _config!.RedmineUrl ?? "");
    var window = new RedmineImportWindow(viewModel)
    {
        Owner = this
    };

    var result = window.ShowDialog();

    if (result == true)
    {
        // 取り込み成功 → プロジェクト一覧を再読み込み
        _projects = await _projectRepo.LoadAllAsync();
        _viewModel?.SetProjects(_projects);

        System.Diagnostics.Debug.WriteLine(
            "[MainWindow] Redmine からプロジェクトを取り込みました");
    }
}

    /// <summary>
    /// 「Redmine に送信」メニュー項目クリック時のハンドラ (Phase 7)。
    /// </summary>
    private void ShowRedmineSubmitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_storage is null || _config is null)
        {
            MessageBox.Show("初期化されていません。", "エラー",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var redmineStore = new RedmineCredentialStore();
        if (string.IsNullOrWhiteSpace(_config?.RedmineUrl) || !redmineStore.Exists)
        {
            MessageBox.Show(
                "Redmine 接続情報が未設定です。\n設定画面で設定してください。",
                "Redmine 未設定",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var aggregator = new TimeEntryAggregator(_storage, _projectRepo!);
        var viewModel = new RedmineSubmitViewModel(
            redmineStore,
            aggregator,
            _storage,
            _redmineClientFactory!,
            _config.RedmineDefaultActivityId,
            _config.RedmineUrl ?? "");

        var window = new RedmineSubmitWindow(viewModel)
        {
            Owner = this
        };

        var result = window.ShowDialog();

        if (result == true)
        {
            // 送信後、履歴を再読み込み (SyncedToRedmine が変わった)
            _viewModel?.RefreshHistoryAsync();
            System.Diagnostics.Debug.WriteLine("[MainWindow] Redmine 送信完了");
        }
    }

    /// <summary>
    /// 「スマホ記録の取り込み」メニュー項目クリック時のハンドラ (Phase 8)。
    /// </summary>
    private async void ShowImportMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_storage is null || _projectRepo is null)
        {
            MessageBox.Show("初期化されていません。", "エラー",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // 有効なプロジェクトのみ (紐付け用)
        var activeProjects = _projects.Where(p => p.IsActive).ToList();

        var parser = new ImportParser();
        var viewModel = new ImportViewModel(parser, _storage, activeProjects);

        var window = new ImportWindow(viewModel)
        {
            Owner = this
        };

        var result = window.ShowDialog();

        if (result == true)
        {
            // 取り込み後、今日の履歴を再読み込み
            if (_viewModel is not null)
            {
                await _viewModel.RefreshHistoryAsync();
            }

            System.Diagnostics.Debug.WriteLine("[MainWindow] スマホ記録を取り込みました");
        }
    }

    /// <summary>
    /// 「履歴編集」メニュー項目クリック時のハンドラ (Phase 3-C)。
    /// </summary>
    private async void ShowHistoryEditMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_storage is null)
        {
            MessageBox.Show(
                "ストレージが初期化されていません。",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        var activeProjects = _projects.Where(p => p.IsActive).ToList();
        var viewModel = new HistoryEditViewModel(_storage, activeProjects);
        var window = new HistoryEditWindow(viewModel)
        {
            Owner = this
        };

        var result = window.ShowDialog();

        if (result == true)
        {
            // 履歴が編集された場合、MainWindow の今日の履歴を再読み込み
            if (_viewModel is not null)
            {
                await _viewModel.RefreshHistoryAsync();
            }

            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] 履歴が編集されました");
        }
    }

    /// <summary>
    /// 「設定」メニュー項目クリック時のハンドラ (Phase 3-A)。
    /// </summary>
    private void ShowSettingsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_config is null)
        {
            MessageBox.Show(
                "設定が読み込まれていません。",
                "エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        // 設定画面用のサービスを準備
        var configLoader = new AppConfigLoader(AppContext.BaseDirectory);
        var migrationService = new LogsMigrationService();
        var redmineStore = new RedmineCredentialStore();

        var settingsViewModel = new SettingsViewModel(
            _config,
            configLoader,
            migrationService,
            redmineStore,
            _redmineClientFactory!);

        var settingsWindow = new SettingsWindow(settingsViewModel)
        {
            Owner = this
        };

        var result = settingsWindow.ShowDialog();

        if (result == true)
        {
            // 保存された場合、_config を再読み込み (次回起動時に完全反映だが、
            // メモリ上の _config も更新しておくと一貫性が保てる)
            System.Diagnostics.Debug.WriteLine(
                "[MainWindow] 設定が保存されました (一部は次回起動時に反映)");
        }
    }
    private void ShowBackupMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_config is null)
        {
            MessageBox.Show("設定が読み込まれていません。", "WorkLogger",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // config.json / projects.json は exe直下/conf (ADR-0041)、logs は DataDirectory 基準
        var exeDir = AppContext.BaseDirectory;
        var confDir = System.IO.Path.Combine(exeDir, "conf");
        var dataDir = System.IO.Path.IsPathRooted(_config.DataDirectory)
            ? _config.DataDirectory
            : System.IO.Path.Combine(exeDir, _config.DataDirectory);

        var appVersion = System.Reflection.Assembly.GetExecutingAssembly()
            .GetName().Version?.ToString() ?? "unknown";

        var viewModel = new ViewModels.BackupViewModel(
            new Services.BackupService(confDir, dataDir), appVersion);  // ← 第1引数 confDir
        var window = new BackupWindow(viewModel) { Owner = this };
        window.ShowDialog();
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ExitApplication();
    }

    // ─── フォーマットヘルパー (リカバリ/業務日跨ぎダイアログ用) ───

    private static string FormatBusinessInfo(CurrentEntryState state)
    {
        if (state.BusinessEntry is null) return "業務: (なし)";
        return $"業務: {state.BusinessEntry.StartTime:yyyy-MM-dd HH:mm} 開始";
    }

    private static string FormatWorkInfo(CurrentEntryState state)
    {
        if (state.WorkEntry is null) return "作業: (なし)";
        return $"作業: {state.WorkEntry.Description} ({state.WorkEntry.StartTime:HH:mm} 開始)";
    }

    private static string FormatSavedAt(CurrentEntryState state)
    {
        return $"最終保存: {state.SavedAt:yyyy-MM-dd HH:mm:ss}";
    }

    private static string FormatPreviousBusinessDate(WorkEntry? businessEntry)
    {
        if (businessEntry is null) return "前回の業務日: (なし)";
        return $"前回の業務日: {businessEntry.BusinessDate:yyyy-MM-dd}";
    }

    private static string FormatBusinessStart(WorkEntry? businessEntry)
    {
        if (businessEntry is null) return "業務開始: (なし)";
        return $"業務開始: {businessEntry.StartTime:HH:mm}";
    }

    private static string FormatBusinessDaySavedAt(DateTimeOffset savedAt)
    {
        return $"最終保存: {savedAt:yyyy-MM-dd HH:mm:ss}";
    }

    private static string FormatCurrentBusinessDate(DateOnly currentBusinessDate)
    {
        return $"現在の業務日: {currentBusinessDate:yyyy-MM-dd}";
    }

    /// <summary>
    /// タスクトレイアイコンを初期化する (Phase 4-A)。
    /// </summary>
    /// <remarks>
    /// アイコンは暫定的にシステムアイコンを使用。
    /// 将来、専用の .ico に差し替え予定。
    /// </remarks>
    private void InitializeTrayIcon()
    {
        _trayIcon = new Hardcodet.Wpf.TaskbarNotification.TaskbarIcon
        {
            ToolTipText = "WorkLogger"
        };

        // app.ico を読み込み
        var iconUri = new Uri("pack://application:,,,/Assets/app.ico");
        var iconStream = System.Windows.Application.GetResourceStream(iconUri)?.Stream;
        if (iconStream is not null)
        {
            _trayIcon.Icon = new System.Drawing.Icon(iconStream);
        }

        // ダブルクリックでウィンドウ表示
        _trayIcon.TrayMouseDoubleClick += (s, e) => ShowMainWindow();

        // 右クリックメニュー (Phase 4A-3)
        _trayIcon.ContextMenu = BuildTrayContextMenu();

        // バルーン通知クリックで記録開始 (Phase 5)
        _trayIcon.TrayBalloonTipClicked += OnBalloonClicked;
    }

    /// <summary>
    /// トレイアイコンの右クリックメニューを構築する (Phase 4A-3)。
    /// </summary>
    private System.Windows.Controls.ContextMenu BuildTrayContextMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu();

        // 「開く」
        var openItem = new System.Windows.Controls.MenuItem { Header = "開く(_O)" };
        openItem.Click += (s, e) => ShowMainWindow();
        menu.Items.Add(openItem);

        menu.Items.Add(new System.Windows.Controls.Separator());

        // 「作業開始」(Phase 4-B)
        var startItem = new System.Windows.Controls.MenuItem { Header = "作業開始(_S)" };
        startItem.Click += (s, e) =>
            Dispatcher.BeginInvoke(
                new Action(async () => await StartTaskFromTray()),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        menu.Items.Add(startItem);

        // 「作業終了」(Phase 4-B)
        var endItem = new System.Windows.Controls.MenuItem { Header = "作業終了(_E)" };
        endItem.Click += async (s, e) =>
            {
                await Task.Delay(200);
                await EndTaskFromTray();
            };
            
        menu.Items.Add(endItem);

        menu.Items.Add(new System.Windows.Controls.Separator());

        // 「終了」
        var exitItem = new System.Windows.Controls.MenuItem { Header = "終了(_X)" };
        exitItem.Click += (s, e) => ExitApplication();
        menu.Items.Add(exitItem);

        // メニューを開く直前に IsEnabled を状態で更新 (予測 B)
        menu.Opened += (s, e) =>
        {
            var isReady = _viewModel?.IsReady ?? false;
            var isRecording = _viewModel?.IsRecording ?? false;
            startItem.IsEnabled = isReady;      // Ready なら作業開始可
            endItem.IsEnabled = isRecording;    // Recording なら作業終了可
        };

        return menu;
    }

    /// <summary>
    /// アプリケーションを完全に終了する (Phase 4A-3)。
    /// </summary>
    /// <remarks>
    /// トレイアイコンを破棄してから終了 (アイコンが残らないように)。
    /// </remarks>
    private void ExitApplication()
    {
        _isExit = true;
        _idleMonitor?.Dispose();
        _trayIcon?.Dispose();
        _hotKeyManager?.Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    /// <summary>
    /// メインウィンドウを表示して前面に持ってくる。
    /// </summary>
    private void ShowMainWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>
    /// トレイメニューから作業開始 (Phase 4-B)。
    /// </summary>
    private async Task StartTaskFromTray()
    {
        if (_viewModel is { } vm && vm.IsReady)
        {
            await vm.StartTaskCommand.ExecuteAsync(null);
        }
    }

    /// <summary>
    /// トレイメニューから作業終了 (Phase 4-B、バルーン通知付き)。
    /// </summary>
    private async Task EndTaskFromTray()
    {
        if (_viewModel is { } vm && vm.IsRecording)
        {
            var taskDesc = vm.WorkDescriptionText;
            await vm.EndTaskCommand.ExecuteAsync(null);

            // トレイ操作もフィードバック (ホットキーと同じ)
            _trayIcon?.ShowBalloonTip(
                "作業終了",
                $"作業を終了しました。\n{taskDesc}",
                Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
        }
    }
    /// <summary>
    /// グローバルホットキーを初期化する (Phase 4-B)。
    /// </summary>
    /// <remarks>
    /// ウィンドウハンドルは Loaded 後に取得可能 (予測 1)。
    /// デフォルト: Ctrl+Shift+Alt+S/E/W。
    /// </remarks>
    private void InitializeHotKeys()
    {
        if (_config is null) return;

        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;

        _hotKeyManager = new HotKeyManager(handle);
        _hotKeyManager.HotKeyPressed += OnHotKeyPressed;

        // config からホットキー登録
        var failed = _hotKeyManager.RegisterFromConfig(
            _config.HotKeyStartTask, _config.HotKeyStartTaskEnabled,
            _config.HotKeyEndTask, _config.HotKeyEndTaskEnabled,
            _config.HotKeyShowWindow, _config.HotKeyShowWindowEnabled);

        // 競合等で失敗したホットキーがあれば通知
        if (failed.Count > 0)
        {
            var names = string.Join(", ", failed);
            System.Diagnostics.Debug.WriteLine(
                $"[MainWindow] ホットキー登録失敗 (競合の可能性): {names}");

            // トレイ通知でユーザーに知らせる
            _trayIcon?.ShowBalloonTip(
                "ホットキー登録失敗",
                $"一部のホットキーが登録できませんでした (競合の可能性)。\n" +
                $"設定画面で変更してください。",
                Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Warning);
        }
    }

    /// <summary>
    /// ホットキー押下時の処理 (Phase 4-B)。
    /// </summary>
    private async void OnHotKeyPressed(HotKeyManager.HotKeyId id)
    {
        switch (id)
        {
            case HotKeyManager.HotKeyId.StartTask:
                // 作業開始 (Ready 状態のみ)
                if (_viewModel is { } vm && vm.IsReady)
                {
                    await vm.StartTaskCommand.ExecuteAsync(null);
                }
                break;

            case HotKeyManager.HotKeyId.EndTask:
                if (_viewModel is { } vm2 && vm2.IsRecording)
                {
                    // 終了する作業内容を取得 (終了前に)
                    var taskDesc = vm2.WorkDescriptionText;

                    await vm2.EndTaskCommand.ExecuteAsync(null);

                    // ホットキー操作は画面を見てない可能性 → バルーン通知でフィードバック
                    _trayIcon?.ShowBalloonTip(
                        "作業終了",
                        $"作業を終了しました。\n{taskDesc}",
                        Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
                }
                break;

            case HotKeyManager.HotKeyId.ShowWindow:
                // ウィンドウ表示
                ShowMainWindow();
                break;
        }
    }

    /// <summary>
    /// アイドルリマインダーを初期化する (Phase 5)。
    /// </summary>
    private void InitializeIdleMonitor()
    {
        if (_config is null) return;

        _idleMonitor = new IdleMonitor();
        _idleMonitor.ReminderTriggered += OnIdleReminderTriggered;
        _idleMonitor.MaxCountReached += OnIdleMaxCountReached;

        _idleMonitor.ApplyConfig(
            _config.IdleReminderEnabled,
            _config.IdleReminderMinutes,
            _config.IdleReminderMaxCount);

        // 初期状態を通知 (起動時は Idle)
        _idleMonitor.NotifyStateChanged(_tracker?.State ?? Models.TrackerState.Idle);
    }

    /// <summary>
    /// アイドルリマインダーのバルーン通知 (Phase 5)。
    /// </summary>
    private void OnIdleReminderTriggered(Models.TrackerState state)
    {
        var (title, message) = state switch
        {
            Models.TrackerState.Idle =>
                ("業務開始のリマインド", "業務を開始し忘れていませんか?\nクリックで業務開始します。"),
            Models.TrackerState.Ready =>
                ("作業開始のリマインド", "作業を開始し忘れていませんか?\nクリックで作業開始します。"),
            _ => ("", "")
        };

        if (string.IsNullOrEmpty(title)) return;

        // バルーン通知 (クリックで開始できるよう、TrayBalloonTipClicked で処理)
        _trayIcon?.ShowBalloonTip(title, message,
            Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
    }

    /// <summary>
    /// バルーン通知クリック時の処理 (Phase 5)。
    /// 現在状態に応じて業務開始 or 作業開始。
    /// </summary>
    private async void OnBalloonClicked(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;

        if (_viewModel.IsIdle)
        {
            // 業務開始 (即実行) → 完了バルーン (ホットキーと同じフィードバック)
            await _viewModel.StartBusinessCommand.ExecuteAsync(null);
            _trayIcon?.ShowBalloonTip("業務開始",
                "業務を開始しました。",
                Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
        }
        else if (_viewModel.IsReady)
        {
            // 作業開始 (ダイアログ経由)
            ShowMainWindow();  // ウィンドウ表示してから
            await _viewModel.StartTaskCommand.ExecuteAsync(null);
        }
    }

    /// <summary>
    /// アイドルリマインダーが N 回に達した時の確認ダイアログ (Phase 5)。
    /// </summary>
    private async void OnIdleMaxCountReached(Models.TrackerState state)
    {
        var stateText = state == Models.TrackerState.Idle ? "業務" : "作業";

        var result = MessageBox.Show(
            $"{stateText}を開始せずに時間が経過しています。\n\n" +
            $"記録を開始しますか?\n\n" +
            $"「いいえ」を選ぶとアプリを終了します。",
            "記録リマインダー",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.Yes);

        if (result == MessageBoxResult.Yes)
        {
            // 記録開始
            ShowMainWindow();
            if (_viewModel is { IsIdle: true })
            {
                await _viewModel.StartBusinessCommand.ExecuteAsync(null);
            }
            else if (_viewModel is { IsReady: true })
            {
                await _viewModel.StartTaskCommand.ExecuteAsync(null);
            }
        }
        else
        {
            // No: アプリ終了 (判断 B)
            ExitApplication();
        }
    }
}