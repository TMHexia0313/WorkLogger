using CommunityToolkit.Mvvm.ComponentModel;
using WorkLogger.Models.Redmine;

namespace WorkLogger.ViewModels;

/// <summary>
/// 送信画面の 1 行 (Phase 7)。
/// </summary>
/// <remarks>
/// TimeEntrySubmission に activity 選択状態を付与。
/// </remarks>
public partial class SubmitItemViewModel : ObservableObject
{
    private readonly TimeEntrySubmission _submission;

    /// <summary>選択中の作業分類 (ComboBox、送信時に使う)。</summary>
    [ObservableProperty]
    private RedmineActivity? _selectedActivity;

    /// <summary>送信対象にするか。</summary>
    [ObservableProperty]
    private bool _isSelected = true;

    public DateOnly SpentOn => _submission.SpentOn;
    public string IssueId => _submission.IssueId;
    public double Hours => _submission.Hours;
    public string Comments => _submission.Comments;
    public IReadOnlyList<Guid> SourceEntryIds => _submission.SourceEntryIds;
    public string ActivityName => _submission.ActivityName;
    public string ProjectDisplayName => _submission.ProjectDisplayName;


    /// <summary>作業分類の選択肢 (全 ViewModel 共通)。</summary>
    public IReadOnlyList<RedmineActivity> ActivityOptions { get; }

    public SubmitItemViewModel(
        TimeEntrySubmission submission,
        IReadOnlyList<RedmineActivity> activityOptions,
        int defaultActivityId)
    {
        _submission = submission;
        ActivityOptions = activityOptions;

        // デフォルト activity を選択状態に
        _selectedActivity = activityOptions.FirstOrDefault(a => a.Id == defaultActivityId)
                            ?? activityOptions.FirstOrDefault();
    }

    /// <summary>送信用の TimeEntrySubmission を生成 (選択した activity_id を反映)。</summary>
    public TimeEntrySubmission ToSubmission()
    {
        return _submission with
        {
            ActivityId = SelectedActivity?.Id ?? _submission.ActivityId
        };
    }
}