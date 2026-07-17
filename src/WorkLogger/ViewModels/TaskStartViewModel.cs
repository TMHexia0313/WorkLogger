using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// TaskStartDialog の ViewModel (Phase 2.3-3)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 2.2 までは TaskStartDialog.xaml.cs にコードビハインドで
/// バリデーション・入力値管理・イベントハンドラを実装していた。
/// Phase 2.3-3 で MVVM 化: この ViewModel に UI ロジックを集約し、
/// View (TaskStartDialog.xaml.cs) は最小化する。
/// </para>
/// <para>
/// CommunityToolkit.Mvvm の属性ベース記述で、
/// INotifyPropertyChanged / ICommand の実装を自動生成する。
/// </para>
/// </remarks>
public partial class TaskStartViewModel : ObservableObject
{
    // ─── 入力プロパティ (Source Generator が Public プロパティを自動生成) ───

    /// <summary>選択されたプロジェクト。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OkCommand))]
    private ProjectMaster? _selectedProject;

    /// <summary>作業内容。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OkCommand))]
    private string _inputDescription = "";

    /// <summary>Redmine チケット番号 (任意)。</summary>
    [ObservableProperty]
    private string _inputRedmineIssueId = "";

    /// <summary>メモ (任意)。</summary>
    [ObservableProperty]
    private string _inputNotes = "";

    // ─── 読み取り専用プロパティ ───

    /// <summary>プロジェクトマスタ一覧 (ComboBox のソース)。</summary>
    public IReadOnlyList<ProjectMaster> Projects { get; }

    // ─── View への通知イベント ───

    /// <summary>
    /// ダイアログを閉じることを View に要求するイベント。
    /// bool 引数は DialogResult (true=OK, false=Cancel)。
    /// </summary>
    /// <remarks>
    /// ViewModel から View を直接触らずに閉じる指示を出す (疎結合)。
    /// View 側がこのイベントを購読して DialogResult 設定と Close() を実行する。
    /// </remarks>
    public event Action<bool>? RequestClose;

    // ─── コンストラクタ ───

    /// <summary>
    /// <see cref="TaskStartViewModel"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="projects">プロジェクトマスタ一覧 (依存性注入)。</param>
    public TaskStartViewModel(IReadOnlyList<ProjectMaster> projects)
    {
        Projects = projects.Where(p => p.IsActive).ToList(); ;
        // 最初のプロジェクトを初期選択 (Phase 1 の TaskStartDialog と同じ動作)
        SelectedProject = projects.FirstOrDefault();
    }

    // ─── コマンド ───

    /// <summary>
    /// OK ボタン押下時のコマンド。
    /// CanOk() が true の時のみ実行可能 (ボタン自動有効/無効化)。
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanOk))]
    private void Ok()
    {
        // Phase 1 の TaskStartDialog にあった "空文字を null に正規化" は
        // XAML の Binding + UpdateSourceTrigger で対応済み。
        // 追加の後処理があればここに書く。
        RequestClose?.Invoke(true);
    }

    /// <summary>
    /// OK ボタンの有効/無効判定。
    /// プロジェクト・作業分類・作業内容の全てが有効なら true。
    /// </summary>
    private bool CanOk() =>
        SelectedProject is not null &&
        CurrentSelection() is not null && // 末端 or 手動が選ばれてる
        !string.IsNullOrWhiteSpace(InputDescription);

    /// <summary>
    /// Cancel ボタン押下時のコマンド。
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }


    // ドリルダウン階層 (Phase 9)
    public ObservableCollection<DrillLevelViewModel> DrillLevels { get; } = new();

    private TicketHierarchy? _hierarchy;

    // SelectedProject 変更時にドリルダウンを初期化
    partial void OnSelectedProjectChanged(ProjectMaster? value)
    {
        BuildFirstLevel();
    }

    /// <summary>第1階層を構築 (手動分類 + チケット根)。</summary>
    private void BuildFirstLevel()
    {
        DrillLevels.Clear();
        if (SelectedProject is null) return;

        _hierarchy = new TicketHierarchy(SelectedProject.Tickets ?? Array.Empty<TicketNode>());

        var items = new List<DrillItem>();

        // 手動分類 (Activities) を先頭に (Q4=B: 混ぜる)
        foreach (var act in SelectedProject.Activities)
        {
            items.Add(new DrillItem
            {
                DisplayName = act.Name,
                IsManual = true,
                HasChildren = false
            });
        }

        // チケット根を追加
        foreach (var root in _hierarchy.GetRoots())
        {
            items.Add(new DrillItem
            {
                DisplayName = root.Subject,
                TicketId = root.Id,
                HasChildren = _hierarchy.HasChildren(root.Id),
                IsManual = false
            });
        }

        DrillLevels.Add(new DrillLevelViewModel(items));
        SubscribeLevel(DrillLevels[0]);
    }

    /// <summary>階層の選択変更を購読。</summary>
    private void SubscribeLevel(DrillLevelViewModel level)
    {
        level.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(DrillLevelViewModel.Selected))
            {
                OnLevelSelectionChanged(level);
            }
        };
    }

    /// <summary>ある階層で選択が変わった → 下位を再構築。</summary>
    private void OnLevelSelectionChanged(DrillLevelViewModel level)
    {
        // この階層より下を削除
        var idx = DrillLevels.IndexOf(level);
        while (DrillLevels.Count > idx + 1)
        {
            DrillLevels.RemoveAt(DrillLevels.Count - 1);
        }

        var sel = level.Selected;

        // 子がいるチケットなら、次の階層を追加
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

        // 末端 or 手動が確定したら、Redmine 番号を手入力欄に反映 (Phase 9)
        var current = CurrentSelection();
        if (current?.RedmineIssueId is { } id)
        {
            InputRedmineIssueId = id; // 手入力欄に自動反映
        }

        // 確定状態を更新 (CanOk / RedmineIssueId)
        OkCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(OutputRedmineIssueId));
    }

    /// <summary>現在の確定選択 (末端 or 手動)。なければ null。</summary>
    private DrillItem? CurrentSelection()
    {
        // 最下位の選択を見る
        var last = DrillLevels.LastOrDefault()?.Selected;
        if (last is null) return null;
        // 確定可能 (手動 or 末端) なら返す
        return last.IsSelectable ? last : null;
    }

    // ─── 出力値取得（Phase 1 の { get; private set; } プロパティの互換） ───

    /// <summary>選択されたプロジェクト ID (呼び出し元が読み取る用)。</summary>
    public string SelectedProjectId => SelectedProject?.Id ?? "";

    /// <summary>Redmine チケット番号 (空文字は null 正規化)。</summary>
    public string? OutputRedmineIssueId
    {
        get
        {
            var sel = CurrentSelection();
            if (sel?.RedmineIssueId is { } id) return id;
            // 手動入力欄があればそれも (既存ロジック維持)
            return string.IsNullOrWhiteSpace(InputRedmineIssueId) ? null : InputRedmineIssueId.Trim();
        }
    }

    /// <summary>メモ (空文字は null 正規化)。</summary>
    public string? OutputNotes =>
        string.IsNullOrWhiteSpace(InputNotes) ? null : InputNotes.Trim();

    /// <summary>作業内容 (Trim 済み)。</summary>
    public string OutputDescription => InputDescription.Trim();

    /// <summary>選択された作業分類名 (呼び出し元用)。</summary>
    public string OutputActivityCategory => CurrentSelection()?.DisplayName ?? "";
}