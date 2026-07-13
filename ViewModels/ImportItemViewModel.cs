using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkLogger.Models;
using WorkLogger.Models.Import;

namespace WorkLogger.ViewModels;

/// <summary>
/// スマホ記録取り込みの 1 行 (Phase 8)。
/// </summary>
/// <remarks>
/// ParsedRecord (作業内容・時刻は確定) に、
/// プロジェクト・作業分類の手動紐付けを付与。
/// Phase 6.5 の Activity 連動を流用。
/// </remarks>
public partial class ImportItemViewModel : ObservableObject
{
    private readonly ParsedRecord _record;
    /// <summary>日付の表示 (MM/dd(曜日)、複数日の識別用、ja-JP)。</summary>
    public string DateDisplay =>
        _record.StartTime.ToString("MM/dd(ddd)", new CultureInfo("ja-JP"));


    /// <summary>取り込み対象にするか。</summary>
    [ObservableProperty]
    private bool _isSelected = true;

    /// <summary>選択中プロジェクト (ComboBox)。変更で Activities 連動。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Activities))]
    private ProjectMaster? _selectedProject;

    /// <summary>選択中の作業分類 (ComboBox)。</summary>
    [ObservableProperty]
    private Activity? _selectedActivity;

    /// <summary>既存 JSONL に同じ記録があるか (重複、Phase 8)。</summary>
    [ObservableProperty]
    private bool _isDuplicate;

    /// <summary>状態表示 (重複なら "重複" 表示)。</summary>
    public string DuplicateMark => IsDuplicate ? "重複" : "";

    // ─── QR/Teams から取得した確定情報 (表示用) ───

    public string Description => _record.Description;
    public DateTimeOffset StartTime => _record.StartTime;
    public DateTimeOffset EndTime => _record.EndTime;

    /// <summary>時刻範囲の表示 (HH:mm-HH:mm)。</summary>
    public string TimeRange =>
        $"{_record.StartTime:HH:mm}-{_record.EndTime:HH:mm}";

    /// <summary>作業日 (開始時刻の日付)。</summary>
    public DateOnly BusinessDate =>
        DateOnly.FromDateTime(_record.StartTime.DateTime);

    // ─── プロジェクト一覧 (ComboBox ソース、有効のみ) ───

    public IReadOnlyList<ProjectMaster> Projects { get; }

    /// <summary>選択プロジェクトの作業分類一覧 (連動)。</summary>
    public IReadOnlyList<Activity> Activities =>
        SelectedProject?.Activities ?? Array.Empty<Activity>();

    public ImportItemViewModel(ParsedRecord record, IReadOnlyList<ProjectMaster> activeProjects)
    {
        _record = record;
        Projects = activeProjects;
        _selectedProject = activeProjects.FirstOrDefault();
    }

    /// <summary>
    /// WorkEntry に変換する (取り込み時)。
    /// </summary>
    public WorkEntry ToWorkEntry()
    {
        return new WorkEntry(
            Id: Guid.NewGuid(),
            Type: EntryType.Work,
            BusinessDate: BusinessDate,
            StartTime: _record.StartTime,
            EndTime: _record.EndTime,
            Description: _record.Description,
            ProjectId: SelectedProject?.Id,
            ActivityCategory: SelectedActivity?.Name,
            RedmineIssueId: SelectedActivity?.RedmineIssueId,  // Activity から自動
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: null);
    }
}