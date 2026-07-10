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
    private readonly RedmineCredentialStore _credentialStore;
    private readonly IProjectRepository _projectRepo;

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
        RedmineCredentialStore credentialStore,
        IProjectRepository projectRepo)
    {
        _credentialStore = credentialStore;
        _projectRepo = projectRepo;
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
            using var client = new RedmineClient(cred.BaseUrl, cred.ApiKey);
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

    /// <summary>選択したプロジェクトを WorkLogger に追加 (マージ保存)。</summary>
    [RelayCommand]
    private async Task ImportAsync()
    {
        var selected = AllProjects.Where(p => p.IsSelected).ToList();
        if (selected.Count == 0)
        {
            RequestShowError?.Invoke("未選択", "追加するプロジェクトを選択してください。");
            return;
        }

        try
        {
            // 既存プロジェクトを読み込み
            var existing = (await _projectRepo.LoadAllAsync()).ToList();

            // 選択分を ProjectMaster に変換
            var imported = selected.Select(p => p.ToProjectMaster()).ToList();

            // マージ (判断 2 = C): Id で照合、既存は更新、新規は追加
            var merged = new List<ProjectMaster>(existing);
            foreach (var imp in imported)
            {
                var idx = merged.FindIndex(m => m.Id == imp.Id);
                if (idx >= 0)
                {
                    merged[idx] = imp;  // 更新
                }
                else
                {
                    merged.Add(imp);    // 追加
                }
            }

            await _projectRepo.SaveAsync(merged);

            RequestShowInfo?.Invoke("追加完了",
                $"{selected.Count} 件のプロジェクトを WorkLogger に追加しました。\n" +
                $"作業分類の調整はプロジェクトマスタ編集で行えます。");

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("保存失敗",
                $"保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(false);
}