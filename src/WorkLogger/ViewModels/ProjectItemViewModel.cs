using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Wordprocessing;
using WorkLogger.Models;

namespace WorkLogger.ViewModels;

/// <summary>
/// プロジェクト 1 件の編集用 ViewModel (Phase 3-B)。
/// </summary>
/// <remarks>
/// <para>
/// ProjectMaster (record、不変) を直接編集できないため、
/// 可変な ViewModel でラップして Binding 編集を可能にする。
/// </para>
/// <para>
/// Phase 2.3-8 の HistoryItemViewModel と同じ発想 (record を VM で包む)。
/// 保存時に ToModel() で record に戻す。
/// </para>
/// </remarks>
public partial class ProjectItemViewModel : ObservableObject
{
    /// <summary>プロジェクト内部 ID。</summary>
    [ObservableProperty]
    private string _id;

    /// <summary>表示名。</summary>
    [ObservableProperty]
    private string _displayName;

    /// <summary>Redmine プロジェクト ID (任意、Phase 6 で使用)。</summary>
    [ObservableProperty]
    private string _redmineProjectId;

    /// <summary>有効フラグ (論理削除、ADR-0024)。</summary>
    [ObservableProperty]
    private bool _isActive;

    /// <summary>
    /// 作業分類の改行区切りテキスト (編集用、判断 2 = B)。
    /// 例: "開発\n会議\nメール対応"
    /// </summary>
    [ObservableProperty]
    private string _activitiesText;

    // 元データ (Tickets 保持用、Phase 9)
    private readonly ProjectMaster? _original;

    /// <summary>
    /// ProjectMaster から編集用 ViewModel を生成する。
    /// </summary>
    public ProjectItemViewModel(ProjectMaster master)
    {
        _original = master;
        _id = master.Id;
        _displayName = master.DisplayName;
        _redmineProjectId = master.RedmineProjectId ?? "";
        _isActive = master.IsActive;
        // Activities を改行区切りテキストに (判断 2 = B)
        // Activity の Name を改行区切りに (手動編集用)
        _activitiesText = string.Join(Environment.NewLine,
            master.Activities.Select(a => a.Name));
    }

    /// <summary>
    /// 新規プロジェクト用の空 ViewModel を生成する。
    /// </summary>
    public ProjectItemViewModel()
    {
        _id = "";
        _displayName = "";
        _redmineProjectId = "";
        _isActive = true;
        _activitiesText = "";
    }

    /// <summary>
    /// 編集内容を ProjectMaster (record) に変換する。
    /// </summary>
    public ProjectMaster ToModel()
    {
        // 改行区切りテキストを Activities リストに (空行は除外)
        var activities = ActivitiesText
             .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
             .Select(a => a.Trim())
             .Where(a => !string.IsNullOrEmpty(a))
             .Select(name => new Activity(name, null))  // ← 手動編集は RedmineIssueId=null
             .ToList();

        return new ProjectMaster(
            Id: Id.Trim(),
            DisplayName: DisplayName.Trim(),
            RedmineProjectId: string.IsNullOrWhiteSpace(RedmineProjectId) ? null : RedmineProjectId.Trim(),
            Activities: activities,
            IsActive: IsActive,
            Tickets: _original?.Tickets);
    }
}