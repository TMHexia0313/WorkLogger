using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// Redmine 送信画面の ViewModel (Phase 7)。
/// </summary>
public partial class RedmineSubmitViewModel : ObservableObject
{
    private readonly IRedmineCredentialStore _credentialStore;
    private readonly TimeEntryAggregator _aggregator;
    private readonly RedmineSubmissionService _sender;
    private readonly IRedmineClientFactory _clientFactory;
    private readonly int _defaultActivityId;
    private readonly string _redmineUrl;

    private IReadOnlyList<RedmineActivity> _activityOptions = new List<RedmineActivity>();


    [ObservableProperty]
    private DateTime _fromDate = DateTime.Today.AddDays(-7);

    [ObservableProperty]
    private DateTime _toDate = DateTime.Today;

    [ObservableProperty]
    private string _statusMessage = "「集計」ボタンで未送信の作業を集計します。";

    /// <summary>送信対象一覧。</summary>
    public ObservableCollection<SubmitItemViewModel> Items { get; } = new();

    // ─── イベント ───

    public event Action<bool>? RequestClose;
    public event Func<string, bool>? RequestConfirmSubmit;
    public event Action<string, string>? RequestShowInfo;
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public RedmineSubmitViewModel(
        IRedmineCredentialStore credentialStore,
        TimeEntryAggregator aggregator,
        IStorageService storage,
        IRedmineClientFactory clientFactory,
        int defaultActivityId,
        string redmineUrl)
    {
        _credentialStore = credentialStore;
        _aggregator = aggregator;
        _sender = new RedmineSubmissionService(storage);
        _clientFactory = clientFactory;
        _redmineUrl = redmineUrl;
        _defaultActivityId = defaultActivityId;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AggregateCommand))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResolveCommand))]
    private bool _isIdle = true;

    [ObservableProperty]
    private string _outsidePendingNotice = "";

    public ObservableCollection<PendingSubmission> Pending { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResolveCommand))]
    private PendingSubmission? _selectedPending;

    private bool CanResolve() => IsIdle && SelectedPending != null;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task AggregateAsync() => RunAsync(RefreshAsync);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task SubmitAsync() => RunAsync(SubmitSelectedAsync);

    [RelayCommand(CanExecute = nameof(CanResolve))]
    private Task ResolveAsync(string decision) => RunAsync(async () =>
    {
        if (SelectedPending is not { } pending) return;
        if (decision is not ("registered" or "unregistered")) return;
        var registered = decision == "registered";
        var action = registered
            ? "Redmine に登録済みと確認し、ローカルを送信済みにしますか？"
            : "Redmine に未登録と確認し、再送候補に戻しますか？\n登録済みの場合は二重計上になります。";
        if (RequestConfirmSubmit?.Invoke($"{pending}\n\n{action}") != true) return;

        await _sender.ResolveAsync(pending, registered);
        await RefreshAsync();
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (!IsIdle) return;
        IsIdle = false;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Items.Clear();
            StatusMessage = "処理に失敗しました。再集計してください。";
            RequestShowError?.Invoke("処理失敗", $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            IsIdle = true;
        }
    }

    private async Task RefreshAsync()
    {
        StatusMessage = "集計中...";
        OutsidePendingNotice = "";
        Items.Clear();
        Pending.Clear();
        SelectedPending = null;
        var from = DateOnly.FromDateTime(FromDate);
        var to = DateOnly.FromDateTime(ToDate);
        var (submissions, pending) = await _aggregator.AggregateWithPendingAsync(from, to, _defaultActivityId);
        foreach (var record in pending) Pending.Add(record);
        SelectedPending = Pending.FirstOrDefault();

        var outsideCount = await _aggregator.CountPendingOutsideAsync(from, to);
        OutsidePendingNotice = outsideCount switch
        {
            null => " 期間外の要確認件数を取得できませんでした。",
            0 => "",
            _ => $" 期間外に要確認が {outsideCount} 件あります。期間を広げて集計してください。"
        };

        if (submissions.Count > 0 && _activityOptions.Count == 0)
        {
            var cred = await _credentialStore.LoadAsync();
            if (cred is null)
            {
                RequestShowError?.Invoke("未設定", "Redmine 接続情報が未設定です。");
                StatusMessage = "接続情報を設定してください。";
                return;
            }
            using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);
            _activityOptions = await client.GetTimeEntryActivitiesAsync();
        }

        foreach (var sub in submissions)
            Items.Add(new SubmitItemViewModel(sub, _activityOptions, _defaultActivityId));

        StatusMessage = submissions.Count == 0
            ? "送信対象の未同期作業はありません。"
            : $"{submissions.Count} 件の送信対象。作業分類を確認して送信してください。";
        if (Pending.Count > 0)
            StatusMessage += $" 要確認 {Pending.Count} 件は除外しました。Redmine の登録内容を照合してください。";
    }

    private async Task SubmitSelectedAsync()
    {
        var selected = Items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            RequestShowError?.Invoke("未選択", "送信する項目を選択してください。");
            return;
        }

        // activity 未選択チェック
        if (selected.Any(i => i.SelectedActivity is null))
        {
            RequestShowError?.Invoke("作業分類未選択", "全ての行で作業分類を選択してください。");
            return;
        }

        // 確認 (本番書き込み、慎重に)
        var confirmed = RequestConfirmSubmit?.Invoke(
            $"{selected.Count} 件を Redmine に送信します。\n\n" +
            $"⚠️ 本番の Redmine に作業時間が登録されます。\n" +
            $"送信してよろしいですか?") ?? false;

        if (!confirmed) return;

        var batch = selected.Select(item => item.ToSubmission()).ToList();
        var cred = await _credentialStore.LoadAsync();
        if (cred is null)
        {
            RequestShowError?.Invoke("未設定", "Redmine 接続情報が未設定です。");
            return;
        }

        StatusMessage = "送信中...";
        Items.Clear();
        var errors = new List<string>();
        using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);
        foreach (var submission in batch)
        {
            var error = await _sender.SubmitAsync(client, submission);
            if (error != null)
                errors.Add($"{submission.SpentOn:yyyy-MM-dd} #{submission.IssueId}: {error}");
        }

        if (errors.Count == 0)
        {
            StatusMessage = $"{batch.Count} 件を Redmine に送信しました。";
            RequestShowInfo?.Invoke("送信完了", StatusMessage);
            IsIdle = true;
            RequestClose?.Invoke(true);
            return;
        }

        RequestShowError?.Invoke("送信結果の確認",
            $"同期完了: {batch.Count - errors.Count} 件\n未完了: {errors.Count} 件\n\n" +
            string.Join("\n", errors.Take(5)));
        await RefreshAsync();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Cancel() => RequestClose?.Invoke(false);
}
