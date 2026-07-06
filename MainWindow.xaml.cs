using System.Collections.Generic;
using System.Linq;
using System.Windows;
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

    /// <summary>プロジェクトマスタ一覧 (作業開始ダイアログで使用予定)。</summary>
    private IReadOnlyList<ProjectMaster> _projects = Array.Empty<ProjectMaster>();

    public MainWindow()
    {
        InitializeComponent();

        // Loaded イベントに初期化ハンドラを登録
        Loaded += MainWindow_Loaded;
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
            _tracker = new TimeTracker(_storage);

            // 5. 履歴表示 (S6-6 で実データ版に置き換え予定)
            LoadSampleHistory();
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
    /// 履歴リストにハードコードのサンプルデータを流し込む (S5 検証用の暫定コード)。
    /// </summary>
    /// <remarks>
    /// S6-6 で TimeTracker + JsonLinesStorage 連携に置き換え予定。
    /// </remarks>
    private void LoadSampleHistory()
    {
        var samples = new List<HistoryDisplayItem>
        {
            new()
            {
                TimeRange = "09:00-10:30",
                Duration = "(1.5h)",
                Description = "ACLリセットツール開発",
                ProjectAndActivity = "[社内業務] / [開発]"
            },
            new()
            {
                TimeRange = "10:30-11:00",
                Duration = "(0.5h)",
                Description = "朝会",
                ProjectAndActivity = "[社内業務] / [会議]"
            },
            new()
            {
                TimeRange = "11:00-12:00",
                Duration = "(1.0h)",
                Description = "メール対応",
                ProjectAndActivity = "[社内業務] / [メール対応]"
            }
        };

        historyList.ItemsSource = samples;
    }
    /// <summary>
    /// TimeTracker の状態に応じて Row 0 (状態表示) と Row 1 (ボタン) を切り替える。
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
            // 暫定: 最初のプロジェクトの最初の作業分類を使う (S7 でダイアログに置換)
            var firstProject = _projects.FirstOrDefault();
            if (firstProject is null)
            {
                MessageBox.Show(
                    "プロジェクトマスタが空です。projects.json を確認してください。",
                    "作業開始",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var firstActivity = firstProject.Activities.FirstOrDefault() ?? "その他";

            await _tracker.StartTaskAsync(
                description: "(暫定) 作業内容未指定",
                projectId: firstProject.Id,
                activityCategory: firstActivity,
                notes: "S7 でダイアログ実装予定");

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

}