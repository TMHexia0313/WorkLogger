using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;

namespace WorkLogger.ViewModels;

/// <summary>
/// BusinessDayDialog の ViewModel (Phase 2.3-5)。
/// </summary>
/// <remarks>
/// <para>
/// 業務日跨ぎ検出時の 3 択ダイアログ。
/// Phase 1 (S9-6) のコードビハインドを MVVM 化。
/// </para>
/// <para>
/// 3 択:
/// - (1) EndYesterdayAt2359: 昨日 23:59 で業務終了扱い (推奨、デフォルト選択)
/// - (2) EndYesterdayAt2200: 昨日 22:00 で業務終了扱い
/// - (3) ContinueAsYesterday: 昨日の業務として続行 (深夜作業扱い)
/// </para>
/// <para>
/// 「判断強制 UI」の思想 (RecoveryDialog と同じ):
/// - キャンセルボタンなし
/// - × ボタン block
/// - 必ず 3 択のいずれかを選んで OK
/// </para>
/// <para>
/// RecoveryDialog との差分:
/// - 破棄選択肢がないため、Func&lt;bool&gt; の確認イベントは不要
/// - 状態情報は業務日情報 (BusinessInfoText) のみ
/// </para>
/// </remarks>
public partial class BusinessDayViewModel : ObservableObject
{

    // ─── 状態表示用プロパティ (View に表示するテキスト) ───

    /// <summary>前回の業務日の表示文字列。</summary>
    public string PreviousBusinessDateText { get; }

    /// <summary>業務開始時刻の表示文字列。</summary>
    public string BusinessStartText { get; }

    /// <summary>最終保存時刻の表示文字列。</summary>
    public string SavedAtText { get; }

    /// <summary>現在の業務日の表示文字列。</summary>
    public string CurrentBusinessDateText { get; }


    // ─── RadioButton の選択状態 (Binding) ───

    /// <summary>(1) 昨日 23:59 で業務終了扱い (デフォルト選択、推奨)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isEndYesterdayAt2359Checked = true;

    /// <summary>(2) 昨日 22:00 で業務終了扱い。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isEndYesterdayAt2200Checked;

    /// <summary>(3) 昨日の業務として続行 (深夜作業扱い)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isContinueAsYesterdayChecked;

    // ─── 選択結果 (計算プロパティ) ───

    /// <summary>
    /// 現在選択されている選択肢 (RadioButton の状態から動的に決定)。
    /// 「RadioButton が真実の源」の設計思想。
    /// </summary>
    public BusinessDayChoice SelectedChoice =>
        IsEndYesterdayAt2200Checked ? BusinessDayChoice.EndYesterdayAt2200 :
        IsContinueAsYesterdayChecked ? BusinessDayChoice.ContinueAsYesterday :
        BusinessDayChoice.EndYesterdayAt2359;  // デフォルト (IsEndYesterdayAt2359Checked)

    // ─── View への通知イベント (疎結合) ───

    /// <summary>
    /// ダイアログを閉じることを View に要求するイベント。
    /// bool 引数は DialogResult (true=OK)。
    /// </summary>
    public event Action<bool>? RequestClose;


    // ─── コンストラクタ ───

    /// <summary>
    /// <see cref="BusinessDayViewModel"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="previousBusinessDate">前回の業務日。</param>
    /// <param name="businessStart">業務開始時刻。</param>
    /// <param name="savedAt">最終保存時刻。</param>
    /// <param name="currentBusinessDate">現在の業務日。</param>
    public BusinessDayViewModel(
        string previousBusinessDate,
        string businessStart,
        string savedAt,
        string currentBusinessDate)
    {
        PreviousBusinessDateText = previousBusinessDate;
        BusinessStartText = businessStart;
        SavedAtText = savedAt;
        CurrentBusinessDateText = currentBusinessDate;
    }


    // ─── コマンド ───

    /// <summary>
    /// OK ボタン押下時のコマンド。
    /// RecoveryDialog と異なり、破棄確認がないためシンプル。
    /// </summary>
    [RelayCommand]
    private void Confirm()
    {
        RequestClose?.Invoke(true);
    }
}