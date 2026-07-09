using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// MainWindow の ViewModel (Phase 2.3-7、Phase 2.3 の集大成)。
/// </summary>
/// <remarks>
/// 状態機械 (TrackerState)、DispatcherTimer による経過時間、
/// 業務/作業の開始終了、履歴表示を担当する最大の ViewModel。
/// </remarks>
public partial class MainViewModel : ObservableObject
{
    // ─── サービス層 ───
    private readonly TimeTracker _tracker;
    private readonly IStorageService _storage;
    private readonly IProjectRepository _projectRepo;

    // ─── DispatcherTimer (経過時間更新用) ───
    private readonly DispatcherTimer _elapsedTimer;

    // ─── プロジェクト名解決用 (7-2 で使用) ───
    private IReadOnlyList<ProjectMaster> _projectList = Array.Empty<ProjectMaster>();

    // ─── 状態プロパティ ───

    /// <summary>現在の状態 (Idle/Ready/Recording)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    [NotifyPropertyChangedFor(nameof(IsRecording))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyCanExecuteChangedFor(nameof(StartBusinessCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartTaskCommand))]
    [NotifyCanExecuteChangedFor(nameof(EndTaskCommand))]
    [NotifyCanExecuteChangedFor(nameof(EndBusinessCommand))]
    private TrackerState _currentState = TrackerState.Idle;

    /// <summary>業務情報テキスト (開始時刻など)。</summary>
    [ObservableProperty]
    private string _businessInfoText = "";

    /// <summary>作業内容テキスト (太字表示用)。</summary>
    [ObservableProperty]
    private string _workDescriptionText = "作業中: (作業内容)";

    /// <summary>プロジェクト/作業分類テキスト (緑表示用)。</summary>
    [ObservableProperty]
    private string _workProjectActivityText = "[プロジェクト] / [作業分類]";



    /// <summary>経過時間テキスト (DispatcherTimer で毎秒更新)。</summary>
    [ObservableProperty]
    private string _elapsedTimeText = "00:00:00";

    // ─── 状態判定の計算プロパティ ───
    public bool IsIdle => CurrentState == TrackerState.Idle;
    public bool IsReady => CurrentState == TrackerState.Ready;
    public bool IsRecording => CurrentState == TrackerState.Recording;

    /// <summary>状態表示テキスト。</summary>
    public string StatusText => CurrentState switch
    {
        TrackerState.Idle => "待機中",
        TrackerState.Ready => "業務中",
        TrackerState.Recording => "作業中",
        _ => "不明"
    };

    // ─── 履歴 (ObservableCollection) ───

    /// <summary>今日の作業履歴。</summary>
    public ObservableCollection<HistoryDisplayItem> HistoryItems { get; } = new();

    // ─── View への通知イベント (ダイアログ呼び出し依頼) ───

    /// <summary>作業開始ダイアログの表示を View に要求。戻り値は入力結果 (キャンセルなら null)。</summary>
    public event Func<(string desc, string projId, string activity, string? redmine, string? notes)?>? RequestStartTaskDialog;
    /// <summary>エラー表示を View に要求 (MessageBox)。引数はタイトルとメッセージ。</summary>
    public event Action<string, string>? RequestShowError;

    /// <summary>プロジェクト一覧の取得を View に要求 (ダイアログに渡す用)。</summary>
    public IReadOnlyList<ProjectMaster> Projects { get; private set; } = Array.Empty<ProjectMaster>();

    // ─── コンストラクタ ───

    public MainViewModel(
        TimeTracker tracker,
        IStorageService storage,
        IProjectRepository projectRepo)
    {
        _tracker = tracker;
        _storage = storage;
        _projectRepo = projectRepo;

        // DispatcherTimer 初期化
        _elapsedTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _elapsedTimer.Tick += OnElapsedTimerTick;
    }

    /// <summary>
    /// DispatcherTimer の Tick 処理 (毎秒)。
    /// 経過時間テキストと業務/作業情報を再計算する。
    /// </summary>
    private void OnElapsedTimerTick(object? sender, EventArgs e)
    {
        // 経過時間の再計算 (Recording 状態のみ)
        if (_tracker.CurrentWorkEntry is not null)
        {
            var elapsed = DateTimeOffset.Now - _tracker.CurrentWorkEntry.StartTime;
            ElapsedTimeText = $"経過: {elapsed:hh\\:mm\\:ss}";
        }

        // 業務情報も再計算 (経過時間が増えるため)
        UpdateBusinessInfoText();
    }

    // ─── コマンド ───

    /// <summary>業務開始 (Idle → Ready)。</summary>
    [RelayCommand(CanExecute = nameof(CanStartBusiness))]
    private async Task StartBusinessAsync()
    {
        await _tracker.StartBusinessAsync();
        SyncFromTracker();
    }
    private bool CanStartBusiness() => IsIdle;

    /// <summary>作業開始 (Ready → Recording)。ダイアログ入力を View に依頼。</summary>
    [RelayCommand(CanExecute = nameof(CanStartTask))]
    private async Task StartTaskAsync()
    {
        // View に作業開始ダイアログの表示を依頼、入力結果を受け取る
        var input = RequestStartTaskDialog?.Invoke();
        if (input is null)
        {
            return;  // キャンセル
        }

        var (desc, projId, activity, redmine, notes) = input.Value;
        await _tracker.StartTaskAsync(desc, projId, activity, redmine, notes);
        SyncFromTracker();
    }
    private bool CanStartTask() => IsReady;

    /// <summary>作業終了 (Recording → Ready)。</summary>
    [RelayCommand(CanExecute = nameof(CanEndTask))]
    private async Task EndTaskAsync()
    {
        await _tracker.EndTaskAsync();
        SyncFromTracker();
        await LoadTodayHistoryAsync();  // 履歴更新 (7-4 で実装)
    }
    private bool CanEndTask() => IsRecording;

    /// <summary>業務終了 (Ready or Recording → Idle)。連鎖遷移 (ADR-0021)。</summary>
    [RelayCommand(CanExecute = nameof(CanEndBusiness))]
    private async Task EndBusinessAsync()
    {
        await _tracker.EndBusinessAsync();
        SyncFromTracker();
        await LoadTodayHistoryAsync();  // 履歴更新 (7-4 で実装)
    }
    private bool CanEndBusiness() => IsReady || IsRecording;
    // ─── 状態同期 (TimeTracker → ViewModel) ───

    /// <summary>
    /// TimeTracker の現在状態を ViewModel のプロパティに同期する。
    /// 状態遷移メソッドの後、および起動時に呼ぶ。
    /// </summary>
    public void SyncFromTracker()
    {
        // 状態を同期 (これで IsIdle/IsReady/IsRecording と各 Command の CanExecute が自動更新)
        CurrentState = _tracker.State;

        // 業務情報テキスト更新
        UpdateBusinessInfoText();

        // 作業情報テキスト更新
        UpdateWorkInfoText();

        // Timer 制御 (Idle 以外で Start)
        if (_tracker.State == TrackerState.Idle)
        {
            _elapsedTimer.Stop();
        }
        else
        {
            _elapsedTimer.Start();
        }
    }

    /// <summary>業務情報テキストを更新する。</summary>
    private void UpdateBusinessInfoText()
    {
        if (_tracker.CurrentBusinessEntry is null)
        {
            BusinessInfoText = "";
            return;
        }

        var start = _tracker.CurrentBusinessEntry.StartTime;
        var elapsed = DateTimeOffset.Now - start;
        BusinessInfoText = $"業務中 (開始: {start:HH:mm}, {(int)elapsed.TotalHours}h {elapsed.Minutes}m)";
    }

    /// <summary>作業情報テキストを更新する。</summary>
    private void UpdateWorkInfoText()
    {
        if (_tracker.CurrentWorkEntry is null)
        {
            WorkDescriptionText = "作業中: (作業内容)";
            WorkProjectActivityText = "[プロジェクト] / [作業分類]";
            ElapsedTimeText = "経過: 00:00:00";
            return;
        }

        var work = _tracker.CurrentWorkEntry;

        WorkDescriptionText = $"作業中: {work.Description}";

        // プロジェクト名解決
        var projectName = _projectList
            .FirstOrDefault(p => p.Id == work.ProjectId)?.DisplayName
            ?? work.ProjectId ?? "(不明)";
        WorkProjectActivityText = $"[{projectName}] / [{work.ActivityCategory ?? "(不明)"}]";

        // 経過時間
        var elapsed = DateTimeOffset.Now - work.StartTime;
        ElapsedTimeText = $"経過: {elapsed:hh\\:mm\\:ss}";
    }

    /// <summary>
    /// プロジェクト一覧を設定する (View から初期化時に渡される)。
    /// </summary>
    public void SetProjects(IReadOnlyList<ProjectMaster> projects)
    {
        _projectList = projects;
        Projects = projects;
    }

    /// <summary>今日の履歴を JSONL から読み込んで HistoryItems に反映する。</summary>
    private async Task LoadTodayHistoryAsync()
    {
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

            // ObservableCollection を Clear + Add で更新 (Phase 2.3-6 のパターン)
            HistoryItems.Clear();
            foreach (var item in displayItems)
            {
                HistoryItems.Add(item);
            }
        }
        catch (Exception ex)
        {
            // 履歴読み込み失敗は View に通知 (RequestShowError イベント経由)
            RequestShowError?.Invoke(
                "履歴の読み込みに失敗しました。",
                $"種類: {ex.GetType().Name}\nメッセージ: {ex.Message}");
        }
    }

    /// <summary>時刻範囲を "HH:mm-HH:mm" 形式で整形する。</summary>
    private static string FormatTimeRange(DateTimeOffset start, DateTimeOffset end)
    {
        return $"{start:HH:mm}-{end:HH:mm}";
    }

    /// <summary>経過時間を "(X.Xh)" 形式で整形する。</summary>
    private static string FormatDuration(TimeSpan? duration)
    {
        if (duration is null)
        {
            return "(不明)";
        }
        return $"({duration.Value.TotalHours:F1}h)";
    }

    /// <summary>プロジェクトIDと作業分類を "[プロジェクト名] / [作業分類]" 形式で整形する。</summary>
    private string FormatProjectAndActivity(string? projectId, string? activityCategory)
    {
        var projectName = _projectList
            .FirstOrDefault(p => p.Id == projectId)?.DisplayName
            ?? projectId ?? "(不明)";
        return $"[{projectName}] / [{activityCategory ?? "(不明)"}]";
    }

    /// <summary>履歴を再読み込みする (View の Loaded から呼ぶ用の公開メソッド)。</summary>
    public async Task RefreshHistoryAsync()
    {
        await LoadTodayHistoryAsync();
    }

    /// <summary>タイマーを停止する (View の Closed から呼ぶ)。</summary>
    public void StopTimer()
    {
        _elapsedTimer.Stop();
    }
}