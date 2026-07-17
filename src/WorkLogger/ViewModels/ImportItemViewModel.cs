using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkLogger.Models;
using WorkLogger.Models.Import;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// スマホ記録取り込みの 1 行 (Phase 8 → v1.2.1 で方針C刷新)。
/// </summary>
/// <remarks>
/// ParsedRecord (作業内容・時刻は確定) に、プロジェクト・作業分類の紐付けを付与。
/// 作業分類は v1.2.1 でドリルダウン化 (HistoryEditItemViewModel から移植)。
/// 各行が自前で DrillLevels を保持 (論点1=A)。新規レコードなので選び直し方式は撤廃 (論点2)。
/// 未選択 = 未確定 = 取り込み対象外 (論点5)。
/// </remarks>
public partial class ImportItemViewModel : ObservableObject
{
    private readonly ParsedRecord _record;
    private TicketHierarchy? _hierarchy;

    public ImportItemViewModel(ParsedRecord record, IReadOnlyList<ProjectMaster> activeProjects)
    {
        _record = record;
        Projects = activeProjects;
        // field 直代入 → OnSelectedProjectChanged を発火させず、明示的に BuildFirstLevel()
        _selectedProject = activeProjects.FirstOrDefault();
        BuildFirstLevel();
    }

    // ─── 一覧 (DataGrid) 表示用: 読み取り専用。ImportViewModel の重複検出が依存 ───

    public string Description => _record.Description;
    public DateTimeOffset StartTime => _record.StartTime;
    public DateTimeOffset EndTime => _record.EndTime;

    /// <summary>日付の表示 (MM/dd(曜日)、複数日の識別用、ja-JP)。</summary>
    public string DateDisplay =>
        _record.StartTime.ToString("MM/dd(ddd)", new CultureInfo("ja-JP"));

    /// <summary>時刻範囲の表示 (HH:mm-HH:mm)。</summary>
    public string TimeRange =>
        $"{_record.StartTime:HH:mm}-{_record.EndTime:HH:mm}";

    /// <summary>作業日 (開始時刻の日付)。深夜跨ぎ非対応の仕様に忠実。</summary>
    public DateOnly BusinessDate =>
        DateOnly.FromDateTime(_record.StartTime.DateTime);

    /// <summary>取り込み対象にするか。重複検出で自動 false 想定。</summary>
    [ObservableProperty]
    private bool _isSelected = true;

    /// <summary>既存 JSONL に同じ記録があるか (重複、Phase 8)。</summary>
    [ObservableProperty]
    private bool _isDuplicate;

    /// <summary>状態表示 (重複なら "重複")。</summary>
    public string DuplicateMark => IsDuplicate ? "重複" : "";

    partial void OnIsDuplicateChanged(bool value) => OnPropertyChanged(nameof(DuplicateMark));

    // ─── プロジェクト (論点3: 編集エリアに配置、選択で第一階層を再構築) ───

    public IReadOnlyList<ProjectMaster> Projects { get; }

    [ObservableProperty]
    private ProjectMaster? _selectedProject;

    partial void OnSelectedProjectChanged(ProjectMaster? value) => BuildFirstLevel();

    // ─── ドリルダウン (HistoryEditItemViewModel と同一パターン) ───

    public ObservableCollection<DrillLevelViewModel> DrillLevels { get; } = new();

    /// <summary>一覧「分類」列に出す確定表示。</summary>
    [ObservableProperty]
    private string _classificationDisplay = "(未選択)";

    /// <summary>取り込みガード用 (論点5): 末端まで選べているか。</summary>
    public bool IsResolved => CurrentSelection() is not null;

    private void BuildFirstLevel()
    {
        DrillLevels.Clear();
        UpdateClassificationDisplay();
        NotifyResolved();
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

        UpdateClassificationDisplay();
        NotifyResolved();
    }

    private DrillItem? CurrentSelection()
    {
        var last = DrillLevels.LastOrDefault()?.Selected;
        return last is { IsSelectable: true } ? last : null;
    }

    private void UpdateClassificationDisplay()
    {
        var sel = CurrentSelection();
        ClassificationDisplay = sel switch
        {
            null => "(未選択)",
            { IsManual: true } => sel.DisplayName,
            _ => sel.RedmineIssueId is { } rid ? $"#{rid} {sel.DisplayName}" : sel.DisplayName
        };
    }

    private void NotifyResolved() => OnPropertyChanged(nameof(IsResolved));

    /// <summary>WorkEntry に変換する (取り込み時)。未確定なら null (論点5 スキップ)。</summary>
    public WorkEntry? ToWorkEntry()
    {
        var sel = CurrentSelection();
        if (sel is null || SelectedProject is null) return null;

        return new WorkEntry(
            Id: Guid.NewGuid(),
            Type: EntryType.Work,
            BusinessDate: BusinessDate,
            StartTime: _record.StartTime,
            EndTime: _record.EndTime,
            Description: _record.Description,
            ProjectId: SelectedProject.Id,
            ActivityCategory: sel.DisplayName,
            RedmineIssueId: sel.IsManual ? null : sel.RedmineIssueId,
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: null);
    }
}