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
    private readonly IStorageService _storage;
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
        _storage = storage;
        _clientFactory = clientFactory;
        _redmineUrl = redmineUrl;
        _defaultActivityId = defaultActivityId;
    }

    // ─── 集計 ───

    [RelayCommand]
    private async Task AggregateAsync()
    {
        StatusMessage = "集計中...";

        var cred = await _credentialStore.LoadAsync();
        if (cred is null)
        {
            RequestShowError?.Invoke("未設定", "Redmine 接続情報が未設定です。");
            return;
        }

        try
        {
            // 作業分類を取得 (未取得なら)
            if (_activityOptions.Count == 0)
            {
                using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);
                _activityOptions = await client.GetTimeEntryActivitiesAsync();
            }

            // 未同期エントリを集計
            var from = DateOnly.FromDateTime(FromDate);
            var to = DateOnly.FromDateTime(ToDate);
            var submissions = await _aggregator.AggregateAsync(from, to, _defaultActivityId);

            Items.Clear();
            foreach (var sub in submissions)
            {
                Items.Add(new SubmitItemViewModel(sub, _activityOptions, _defaultActivityId));
            }

            StatusMessage = submissions.Count == 0
                ? "送信対象の未同期作業はありません。"
                : $"{submissions.Count} 件の送信対象。作業分類を確認して送信してください。";
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("集計失敗",
                $"集計に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
            StatusMessage = "集計失敗";
        }
    }

    // ─── 送信 ───

    [RelayCommand]
    private async Task SubmitAsync()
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

        var cred = await _credentialStore.LoadAsync();
        if (cred is null) return;

        StatusMessage = "送信中...";

        int successCount = 0;
        var errors = new List<string>();

        using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);

        foreach (var item in selected)
        {
            var submission = item.ToSubmission();
            var (success, message) = await client.PostTimeEntryAsync(submission);

            if (success)
            {
                successCount++;
                // 同期フラグ更新 (7-E)
                await MarkAsSyncedAsync(submission.SourceEntryIds, submission.SpentOn);
            }
            else
            {
                errors.Add(message);
            }
        }

        // 結果表示
        if (errors.Count == 0)
        {
            RequestShowInfo?.Invoke("送信完了",
                $"{successCount} 件を Redmine に送信しました。");
            RequestClose?.Invoke(true);
        }
        else
        {
            RequestShowError?.Invoke("一部送信失敗",
                $"成功: {successCount} 件\n失敗: {errors.Count} 件\n\n" +
                string.Join("\n", errors.Take(5)));
            // 成功分は同期済みなので、再集計すれば失敗分だけ残る
            await AggregateAsync();
        }
    }

    /// <summary>
    /// 送信成功した WorkEntry の SyncedToRedmine を true に更新する (Phase 7-E)。
    /// </summary>
    /// <param name="entryIds">同期済みにする WorkEntry の Id。</param>
    /// <param name="businessDate">対象業務日 (JSONL ファイル特定用)。</param>
    private async Task MarkAsSyncedAsync(IReadOnlyList<Guid> entryIds, DateOnly businessDate)
    {
        // 該当日の全エントリを読み込み
        var entries = await _storage.ReadByBusinessDateAsync(businessDate);

        // SourceEntryIds に含まれるものは SyncedToRedmine=true に
        var idSet = entryIds.ToHashSet();
        var updated = entries
            .Select(e => idSet.Contains(e.Id)
                ? e with { SyncedToRedmine = true }  // 同期済みに更新
                : e)
            .ToList();

        // 全書き換え (Phase 3-C の OverwriteByBusinessDate、バックアップ付き)
        await _storage.OverwriteByBusinessDateAsync(businessDate, updated);
    }

    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(false);
}