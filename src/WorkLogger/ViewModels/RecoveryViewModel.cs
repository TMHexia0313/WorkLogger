using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;

namespace WorkLogger.ViewModels;

/// <summary>
/// RecoveryDialog の ViewModel (Phase 2.3-4)。
/// </summary>
/// <remarks>
/// <para>
/// 未完了エントリのリカバリ処理を選択する 4 択ダイアログ。
/// Phase 1 のコードビハインドを MVVM 化。
/// </para>
/// <para>
/// 4 択:
/// - (1) EndAtSavedTime: 最終保存時刻で業務終了扱い (推奨、デフォルト選択)
/// - (2) EndAtNow: 今から業務終了扱い
/// - (3) Restore: そのまま復元して続きから作業
/// - (4) Discard: 破棄 (2 段階確認あり)
/// </para>
/// <para>
/// 「判断強制 UI」の思想 (S9-5 で確立):
/// - キャンセルボタンなし
/// - × ボタン block
/// - 必ず 4 択のいずれかを選んで OK
/// </para>
/// </remarks>
public partial class RecoveryViewModel : ObservableObject
{
    // ─── 状態表示用プロパティ (View に表示するテキスト) ───

    /// <summary>進行中の業務エントリの表示文字列。</summary>
    public string BusinessInfoText { get; }

    /// <summary>進行中の作業エントリの表示文字列 (作業なしなら "(なし)")。</summary>
    public string WorkInfoText { get; }

    /// <summary>最終保存時刻の表示文字列。</summary>
    public string SavedAtText { get; }

    // ─── RadioButton の選択状態 (Binding) ───

    /// <summary>(1) 最終保存時刻で業務終了扱い (デフォルト選択)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isEndAtSavedTimeChecked = true;

    /// <summary>(2) 今から業務終了扱い。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isEndAtNowChecked;

    /// <summary>(3) そのまま復元。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isRestoreChecked;

    /// <summary>(4) 破棄。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChoice))]
    private bool _isDiscardChecked;

    // ─── 選択結果 (呼び出し元が読み取る用の計算プロパティ) ───

    /// <summary>
    /// 現在選択されている選択肢 (RadioButton の状態から動的に決定)。
    /// 「RadioButton が真実の源」の設計思想。
    /// </summary>
    public RecoveryChoice SelectedChoice =>
        IsEndAtNowChecked ? RecoveryChoice.EndAtNow :
        IsRestoreChecked ? RecoveryChoice.Restore :
        IsDiscardChecked ? RecoveryChoice.Discard :
        RecoveryChoice.EndAtSavedTime;  // デフォルト (IsEndAtSavedTimeChecked)

    // ─── View への通知イベント (疎結合) ───

    /// <summary>
    /// ダイアログを閉じることを View に要求するイベント。
    /// bool 引数は DialogResult (true=OK)。
    /// </summary>
    public event Action<bool>? RequestClose;

    /// <summary>
    /// (4) 破棄選択時、View に確認ダイアログの表示を要求するイベント。
    /// View 側で MessageBox を表示し、true (Yes) or false (No) を返す。
    /// </summary>
    /// <remarks>
    /// ViewModel から MessageBox を直接呼ばず、View 経由にすることで疎結合を維持。
    /// テスト時はモックで代替可能。
    /// </remarks>
    public event Func<bool>? ConfirmDiscardRequested;

    // ─── コンストラクタ ───

    /// <summary>
    /// <see cref="RecoveryViewModel"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="businessInfo">業務エントリの表示文字列。</param>
    /// <param name="workInfo">作業エントリの表示文字列。</param>
    /// <param name="savedAt">最終保存時刻の表示文字列。</param>
    public RecoveryViewModel(string businessInfo, string workInfo, string savedAt)
    {
        BusinessInfoText = businessInfo;
        WorkInfoText = workInfo;
        SavedAtText = savedAt;
    }

    // ─── コマンド ───

    /// <summary>
    /// OK ボタン押下時のコマンド。
    /// (4) 破棄選択時は View に確認を要求、それ以外は即座に閉じる。
    /// </summary>
    [RelayCommand]
    private void Confirm()
    {
        if (SelectedChoice == RecoveryChoice.Discard)
        {
            // View に「確認ダイアログを表示して」と依頼
            var confirmed = ConfirmDiscardRequested?.Invoke() ?? false;
            if (!confirmed)
            {
                // ユーザーが No なら閉じない
                return;
            }
        }

        RequestClose?.Invoke(true);
    }
}