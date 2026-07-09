using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// プロジェクトマスタ編集画面の ViewModel (Phase 3-B、CRUD)。
/// </summary>
/// <remarks>
/// マスター・ディテール構成 (判断 1 = C):
/// - 左: プロジェクト一覧 (ObservableCollection)
/// - 右: 選択したプロジェクトの編集フォーム
/// 論理削除 (判断 3 = A、ADR-0024): 削除は IsActive=false にする。
/// </remarks>
public partial class ProjectMasterViewModel : ObservableObject
{
    private readonly IProjectRepository _projectRepo;

    // ─── プロジェクト一覧 (マスター) ───

    /// <summary>編集中のプロジェクト一覧。</summary>
    public ObservableCollection<ProjectItemViewModel> Projects { get; } = new();

    // ─── 選択中のプロジェクト (ディテール) ───

    /// <summary>選択中のプロジェクト (右側の編集フォーム)。</summary>
    [ObservableProperty]
    private ProjectItemViewModel? _selectedProject;

    // ─── View への通知イベント ───

    /// <summary>ダイアログを閉じる要求 (true=保存完了)。</summary>
    public event Action<bool>? RequestClose;

    /// <summary>情報表示を View に要求。</summary>
    public event Action<string, string>? RequestShowInfo;

    /// <summary>エラー表示を View に要求。</summary>
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public ProjectMasterViewModel(
        IReadOnlyList<ProjectMaster> projects,
        IProjectRepository projectRepo)
    {
        _projectRepo = projectRepo;

        // 全プロジェクト (IsActive 問わず) を編集用 VM に変換して読み込み
        foreach (var master in projects)
        {
            Projects.Add(new ProjectItemViewModel(master));
        }

        SelectedProject = Projects.FirstOrDefault();
    }

    // ─── コマンド ───

    /// <summary>新規プロジェクトを追加する。</summary>
    [RelayCommand]
    private void Add()
    {
        var newProject = new ProjectItemViewModel
        {
            Id = "new-project",
            DisplayName = "新規プロジェクト",
            IsActive = true
        };
        Projects.Add(newProject);
        SelectedProject = newProject;  // 追加したものを選択
    }

    /// <summary>無効化/有効化ボタンのラベル (選択中の IsActive で切替)。</summary>
    public string ToggleActiveButtonText =>
        SelectedProject?.IsActive == false ? "有効化" : "無効化";
    /// <summary>全プロジェクトを保存する。</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        // バリデーション: Id と DisplayName が空でないか
        foreach (var project in Projects)
        {
            if (string.IsNullOrWhiteSpace(project.Id) ||
                string.IsNullOrWhiteSpace(project.DisplayName))
            {
                RequestShowError?.Invoke(
                    "入力エラー",
                    "ID と表示名は必須です。空の項目があります。");
                return;
            }
        }

        // Id の重複チェック
        var ids = Projects.Select(p => p.Id.Trim()).ToList();
        if (ids.Count != ids.Distinct().Count())
        {
            RequestShowError?.Invoke(
                "入力エラー",
                "プロジェクト ID が重複しています。");
            return;
        }

        try
        {
            // 全 ViewModel を ProjectMaster (record) に変換
            var masters = Projects.Select(p => p.ToModel()).ToList();
            await _projectRepo.SaveAsync(masters);

            RequestShowInfo?.Invoke(
                "保存しました",
                "プロジェクトマスタを保存しました。\n変更は次回起動時に反映されます。");

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke(
                "保存失敗",
                $"保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }
}