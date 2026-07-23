using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// Redmine プロジェクト取得画面の ViewModel (Phase 6-D)。
/// </summary>
/// <remarks>
/// Redmine から全プロジェクト取得 → チェックボックス選択 →
/// ProjectMaster に変換して既存 projects.json にマージ保存。
/// </remarks>
public partial class RedmineImportViewModel : ObservableObject
{
    private readonly IRedmineCredentialStore _credentialStore;
    private readonly IProjectRepository _projectRepo;
    private readonly IRedmineClientFactory _clientFactory;
    private readonly string _redmineUrl;

    /// <summary>全プロジェクト (取得結果)。</summary>
    public ObservableCollection<RedmineProjectItemViewModel> AllProjects { get; } = new();

    /// <summary>表示用 (検索フィルタ後)。</summary>
    public ObservableCollection<RedmineProjectItemViewModel> FilteredProjects { get; } = new();

    /// <summary>検索キーワード。</summary>
    [ObservableProperty]
    private string _searchText = "";

    /// <summary>ステータスメッセージ。</summary>
    [ObservableProperty]
    private string _statusMessage = "「取得」ボタンで Redmine からプロジェクトを取得します。";

    // ─── イベント ───

    public event Action<bool>? RequestClose;
    public event Action<string, string>? RequestShowInfo;
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public RedmineImportViewModel(
        IRedmineCredentialStore credentialStore,
        IProjectRepository projectRepo,
        IRedmineClientFactory clientFactory,
        string redmineUrl)
    {
        _credentialStore = credentialStore;
        _projectRepo = projectRepo;
        _clientFactory = clientFactory;
        _redmineUrl = redmineUrl;
    }

    // ─── 検索フィルタ ───

    partial void OnSearchTextChanged(string value)
    {
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredProjects.Clear();
        var keyword = SearchText.Trim();
        var items = string.IsNullOrEmpty(keyword)
            ? AllProjects
            : AllProjects.Where(p =>
                p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                p.Identifier.Contains(keyword, StringComparison.OrdinalIgnoreCase));

        foreach (var item in items)
        {
            FilteredProjects.Add(item);
        }
    }

    // ─── コマンド ───

    /// <summary>Redmine から全プロジェクト取得。</summary>
    [RelayCommand]
    private async Task FetchAsync()
    {
        StatusMessage = "取得中...";

        var cred = await _credentialStore.LoadAsync();
        if (cred is null)
        {
            RequestShowError?.Invoke("未設定",
                "Redmine 接続情報が未設定です。\n設定画面で URL と API キーを設定してください。");
            StatusMessage = "未設定";
            return;
        }

        try
        {
            using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);
            var projects = await client.GetAllProjectsAsync();

            AllProjects.Clear();
            foreach (var p in projects)
            {
                AllProjects.Add(new RedmineProjectItemViewModel(p));
            }

            ApplyFilter();
            StatusMessage = $"{projects.Count} 件取得しました。使うものにチェックを入れてください。";
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("取得失敗",
                $"プロジェクトの取得に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
            StatusMessage = "取得失敗";
        }
    }

    /// <summary>選択したプロジェクトを WorkLogger に追加 (チケットも取得、Phase 6.5-G)。</summary>
    [RelayCommand]
    private async Task ImportAsync()
    {
        var selected = AllProjects.Where(p => p.IsSelected).ToList();
        if (selected.Count == 0)
        {
            RequestShowError?.Invoke("未選択", "追加するプロジェクトを選択してください。");
            return;
        }

        var cred = await _credentialStore.LoadAsync();
        if (cred is null)
        {
            RequestShowError?.Invoke("未設定", "Redmine 接続情報が未設定です。");
            return;
        }

        try
        {
            StatusMessage = "チケットを取得中...";

            var existing = (await _projectRepo.LoadAllAsync()).ToList();
            var merged = new List<ProjectMaster>(existing);

            using var client = _clientFactory.Create(_redmineUrl, cred.ApiKey);

            int totalTickets = 0;

            foreach (var proj in selected)
            {
                // このプロジェクトの末端(リーフ)チケットを取得 (Phase 9)
                // 進捗通知でUI固まり防止
                var progress = new Progress<int>(count =>
                    StatusMessage = $"「{proj.Name}」のチケット取得中... {count} 件");

                // 全チケットを階層ノードとして取得 (Phase 9)
                var tickets = await client.GetTicketNodesAsync(proj.Id.ToString(), progress);
                totalTickets += tickets.Count;

                // 手動分類は「その他」のみ (Activities)
                var activities = new List<Activity> { new Activity("その他", null) };

                // ProjectMaster 生成 (Activities=手動, Tickets=階層チケット)
                var master = new ProjectMaster(
                    Id: proj.Identifier,
                    DisplayName: proj.Name,
                    RedmineProjectId: proj.Id.ToString(),
                    Activities: activities,
                    IsActive: true,
                    Tickets: tickets);  // ← 階層チケット

                // マージ (Id 照合)
                var idx = merged.FindIndex(m => m.Id == master.Id);
                if (idx >= 0)
                {
                    merged[idx] = master;
                }
                else
                {
                    merged.Add(master);
                }
            }

            await _projectRepo.SaveAsync(merged);

            RequestShowInfo?.Invoke("追加完了",
                $"{selected.Count} プロジェクト、{totalTickets} チケットを追加しました。\n" +
                $"作業分類の調整はプロジェクトマスタ編集で行えます。");

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("取得失敗",
                $"チケット取得/保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
            StatusMessage = "失敗";
        }
    }

    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(false);
}