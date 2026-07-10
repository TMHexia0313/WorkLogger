using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;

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
    [NotifyPropertyChangedFor(nameof(Activities))]
    [NotifyCanExecuteChangedFor(nameof(OkCommand))]
    private ProjectMaster? _selectedProject;

    /// <summary>選択された作業分類。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OkCommand))]
    private Activity? _selectedActivity;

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

    /// <summary>
    /// 選択されたプロジェクトの作業分類一覧 (計算プロパティ)。
    /// SelectedProject が変わると自動的に再計算される
    /// (SelectedProject の [NotifyPropertyChangedFor] の効果)。
    /// </summary>
    public IReadOnlyList<Activity> Activities =>
        SelectedProject?.Activities ?? Array.Empty<Activity>();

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
        SelectedActivity is not null &&
        !string.IsNullOrWhiteSpace(InputDescription);

    /// <summary>
    /// Cancel ボタン押下時のコマンド。
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }

    /// <summary>
    /// Activity 選択時、Redmine チケット番号を自動反映 (Phase 6.5、判断 2/3)。
    /// </summary>
    partial void OnSelectedActivityChanged(Activity? value)
    {
        // チケット紐付けがある Activity なら、Redmine 番号欄に自動セット
        // (手動分類は RedmineIssueId=null なので手入力欄はクリアしない)
        if (value?.RedmineIssueId is not null)
        {
            InputRedmineIssueId = value.RedmineIssueId;  // 手入力欄に反映 (上書き可)
        }
    }

    // ─── 出力値取得（Phase 1 の { get; private set; } プロパティの互換） ───

    /// <summary>選択されたプロジェクト ID (呼び出し元が読み取る用)。</summary>
    public string SelectedProjectId => SelectedProject?.Id ?? "";

    /// <summary>Redmine チケット番号 (空文字は null 正規化)。</summary>
    public string? OutputRedmineIssueId =>
        string.IsNullOrWhiteSpace(InputRedmineIssueId) ? null : InputRedmineIssueId.Trim();

    /// <summary>メモ (空文字は null 正規化)。</summary>
    public string? OutputNotes =>
        string.IsNullOrWhiteSpace(InputNotes) ? null : InputNotes.Trim();

    /// <summary>作業内容 (Trim 済み)。</summary>
    public string OutputDescription => InputDescription.Trim();

    /// <summary>選択された作業分類名 (呼び出し元用)。</summary>
    public string OutputActivityCategory => SelectedActivity?.Name ?? "";
}