using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// 履歴編集 1 件の可変 ViewModel (Phase 3-C)。
/// </summary>
/// <remarks>
/// ProjectId/ActivityCategory は ComboBox 連動でマスタから選択 (手入力の不整合防止)。
/// 既存が無効プロジェクトの場合、変更しなければ元の値を保持 (データ保護、判断 A)。
/// </remarks>
public partial class HistoryEditItemViewModel : ObservableObject
{
    private readonly Guid _id;
    private readonly EntryType _type;
    private readonly DateOnly _businessDate;
    private readonly DateTimeOffset _originalStartTime;

    // 既存値の保持 (無効プロジェクト等で ComboBox 選択できない場合の fallback)
    private readonly string? _originalProjectId;
    private readonly string? _originalActivityCategory;

    // 時刻を HH/MM 分離 (ハイブリッド: IsEditable ComboBox で入力/選択両対応)
    [ObservableProperty] private string _startHour;
    [ObservableProperty] private string _startMinute;
    [ObservableProperty] private string _endHour;
    [ObservableProperty] private string _endMinute;

    /// <summary>時 の選択肢 (00〜23)。</summary>
    public IReadOnlyList<string> HourOptions { get; } =
        Enumerable.Range(0, 24).Select(h => h.ToString("D2")).ToList();

    /// <summary>分 の選択肢 (00〜59)。</summary>
    public IReadOnlyList<string> MinuteOptions { get; } =
        Enumerable.Range(0, 60).Select(m => m.ToString("D2")).ToList();

    [ObservableProperty]
    private string _description;

    /// <summary>選択中プロジェクト (ComboBox)。変更で Activities 連動。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Activities))]
    private ProjectMaster? _selectedProject;

    [ObservableProperty]
    private string _redmineIssueId;

    [ObservableProperty]
    private string _notes;

    /// <summary>プロジェクト一覧 (ComboBox ソース、有効のみ)。</summary>
    public IReadOnlyList<ProjectMaster> Projects { get; }

    /// <summary>選択プロジェクトの作業分類一覧 (連動)。</summary>
    public IReadOnlyList<Activity> Activities =>
        SelectedProject?.Activities ?? Array.Empty<Activity>();

    public string TypeText => _type.ToString();

    /// <summary>既存 WorkEntry から編集用 VM を生成。</summary>
    public HistoryEditItemViewModel(WorkEntry entry, IReadOnlyList<ProjectMaster> activeProjects)
    {
        _id = entry.Id;
        _type = entry.Type;
        _businessDate = entry.BusinessDate;
        _originalStartTime = entry.StartTime;
        _originalProjectId = entry.ProjectId;
        _originalActivityCategory = entry.ActivityCategory;

        // StartTime を HH/MM に分解
        _startHour = entry.StartTime.ToString("HH");
        _startMinute = entry.StartTime.ToString("mm");
        if (entry.EndTime is { } end)
        {
            _endHour = end.ToString("HH");
            _endMinute = end.ToString("mm");
        }
        else
        {
            _endHour = "";
            _endMinute = "";
        }
        _description = entry.Description ?? "";
        _redmineIssueId = entry.RedmineIssueId ?? "";
        _notes = entry.Notes ?? "";

        Projects = activeProjects;

        // 既存 ProjectId から SelectedProject を解決 (無効プロジェクトなら null)
        _selectedProject = activeProjects.FirstOrDefault(p => p.Id == entry.ProjectId);
        BuildFirstLevel();
    }

    /// <summary>新規エントリ用。</summary>
    public HistoryEditItemViewModel(
        DateOnly businessDate,
        DateTimeOffset baseTime,
        IReadOnlyList<ProjectMaster> activeProjects)
    {
        _id = Guid.NewGuid();
        _type = EntryType.Work;
        _businessDate = businessDate;
        _originalStartTime = baseTime;
        _originalProjectId = null;
        _originalActivityCategory = null;

        _startHour = baseTime.ToString("HH");
        _startMinute = baseTime.ToString("mm");
        _endHour = "";
        _endMinute = "";
        _description = "";
        _redmineIssueId = "";
        _notes = "";

        Projects = activeProjects;
        _selectedProject = activeProjects.FirstOrDefault();
        BuildFirstLevel();
    }

    /// <summary>編集内容を WorkEntry に変換。</summary>
    public WorkEntry ToModel()
    {
        var offset = _originalStartTime.Offset;
        var datePart = _businessDate.ToDateTime(TimeOnly.MinValue);

        var start = ParseTime(StartHour, StartMinute, datePart, offset);
        DateTimeOffset? end =
            (string.IsNullOrWhiteSpace(EndHour) && string.IsNullOrWhiteSpace(EndMinute))
                ? null
                : ParseTime(EndHour, EndMinute, datePart, offset);

        return new WorkEntry(
            Id: _id,
            Type: _type,
            BusinessDate: _businessDate,
            StartTime: start,
            EndTime: end,
            Description: string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            ProjectId: SelectedProject?.Id ?? _originalProjectId,
            ActivityCategory: CurrentSelection()?.DisplayName ?? _originalActivityCategory,
            RedmineIssueId: string.IsNullOrWhiteSpace(RedmineIssueId) ? null : RedmineIssueId.Trim(),
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim());
    }

    /// <summary>時・分の文字列を DateTimeOffset に変換 (範囲チェック付き)。</summary>
    private static DateTimeOffset ParseTime(string hour, string minute, DateTime datePart, TimeSpan offset)
    {
        if (!int.TryParse(hour, out var h) || h < 0 || h > 23)
            throw new FormatException($"時が不正です: '{hour}' (0-23)");
        if (!int.TryParse(minute, out var m) || m < 0 || m > 59)
            throw new FormatException($"分が不正です: '{minute}' (0-59)");

        var dateTime = datePart.AddHours(h).AddMinutes(m);
        return new DateTimeOffset(dateTime, offset);
    }

        // ドリルダウン階層 (Phase 9、TaskStart から移植)
    public ObservableCollection<DrillLevelViewModel> DrillLevels { get; } = new();
    private TicketHierarchy? _hierarchy;

    partial void OnSelectedProjectChanged(ProjectMaster? value)
    {
        BuildFirstLevel();
    }

    private void BuildFirstLevel()
    {
        DrillLevels.Clear();
        if (SelectedProject is null) return;

        _hierarchy = new TicketHierarchy(SelectedProject.Tickets ?? Array.Empty<TicketNode>());

        var items = new List<DrillItem>();

        // 手動分類
        foreach (var act in SelectedProject.Activities)
            items.Add(new DrillItem { DisplayName = act.Name, IsManual = true, HasChildren = false });

        // チケット根
        foreach (var root in _hierarchy.GetRoots())
            items.Add(new DrillItem
            {
                DisplayName = root.Subject,
                TicketId = root.Id,
                HasChildren = _hierarchy.HasChildren(root.Id),
                IsManual = false
            });

        DrillLevels.Add(new DrillLevelViewModel(items));
        SubscribeLevel(DrillLevels[0]);
    }

    private void SubscribeLevel(DrillLevelViewModel level)
    {
        level.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(DrillLevelViewModel.Selected))
                OnLevelSelectionChanged(level);
        };
    }

    private void OnLevelSelectionChanged(DrillLevelViewModel level)
    {
        var idx = DrillLevels.IndexOf(level);
        while (DrillLevels.Count > idx + 1)
            DrillLevels.RemoveAt(DrillLevels.Count - 1);

        var sel = level.Selected;
        if (sel is { IsManual: false, HasChildren: true, TicketId: { } pid } && _hierarchy is not null)
        {
            var children = _hierarchy.GetChildren(pid)
                .Select(c => new DrillItem
                {
                    DisplayName = c.Subject,
                    TicketId = c.Id,
                    HasChildren = _hierarchy.HasChildren(c.Id),
                    IsManual = false
                })
                .ToList();
            var next = new DrillLevelViewModel(children);
            DrillLevels.Add(next);
            SubscribeLevel(next);
        }

        // 末端確定 → Redmine 番号を手入力欄に反映 (選び直し方式)
        var current = CurrentSelection();
        if (current?.RedmineIssueId is { } id)
            RedmineIssueId = id;
    }

    private DrillItem? CurrentSelection()
    {
        var last = DrillLevels.LastOrDefault()?.Selected;
        return last is { IsSelectable: true } ? last : null;
    }
    // HistoryEditItemViewModel に追加
    public string CurrentActivityLabel =>
        $"現在: {_originalActivityCategory ?? "(未設定)"}";
}