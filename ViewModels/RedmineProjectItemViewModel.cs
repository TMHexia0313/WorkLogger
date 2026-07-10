using CommunityToolkit.Mvvm.ComponentModel;
using WorkLogger.Models;
using WorkLogger.Models.Redmine;


namespace WorkLogger.ViewModels;

/// <summary>
/// Redmine プロジェクト取得画面の 1 件 (Phase 6-D)。
/// </summary>
/// <remarks>
/// RedmineProject (DTO) に選択状態 (IsSelected) を付与したラッパー。
/// </remarks>
public partial class RedmineProjectItemViewModel : ObservableObject
{
    private readonly RedmineProject _project;

    [ObservableProperty]
    private bool _isSelected;

    public int Id => _project.Id;
    public string Name => _project.Name;
    public string Identifier => _project.Identifier;

    public RedmineProjectItemViewModel(RedmineProject project)
    {
        _project = project;
    }

    /// <summary>ProjectMaster に変換する (RedmineProjectId 紐付け)。</summary>
    public Models.ProjectMaster ToProjectMaster()
    {
        return new Models.ProjectMaster(
            Id: _project.Identifier,        // Redmine の identifier を WorkLogger の Id に
            DisplayName: _project.Name,
            RedmineProjectId: _project.Id.ToString(),  // Redmine の数値 ID を紐付け
            Activities: new List<Activity>
            {
                new Activity("開発", null),
                new Activity("会議", null),
                new Activity("その他", null)
            },
            IsActive: true);
    }
}