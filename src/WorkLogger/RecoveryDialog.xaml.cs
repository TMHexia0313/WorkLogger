using System.ComponentModel;
using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 起動時リカバリダイアログ (Phase 2.3-4 で MVVM 化)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 (S9-5) では 100 行超のコードビハインドで
/// 4 択の RadioButton 判定・破棄確認・× ボタン block を実装していた。
/// Phase 2.3-4 で <see cref="RecoveryViewModel"/> に UI ロジックを集約し、
/// このコードビハインドは最小化する。
/// </para>
/// <para>
/// 「判断強制 UI」の思想は継続:
/// - キャンセルボタンなし
/// - × ボタン block (Window.Closing で無効化)
/// - 必ず 4 択のいずれかを選んで OK
/// </para>
/// </remarks>
public partial class RecoveryDialog : Window
{
    /// <summary>この Dialog の ViewModel (呼び出し元が結果を取得する用)。</summary>
    public RecoveryViewModel ViewModel { get; }

    /// <summary>OK ボタンで正常に閉じたか (× ボタン block 用フラグ)。</summary>
    private bool _closedByOk;

    public RecoveryDialog(RecoveryViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // ViewModel からの「閉じる」要求を購読 (疎結合)
        viewModel.RequestClose += HandleRequestClose;

        // ViewModel からの「破棄確認」要求を購読
        // View 側で MessageBox を表示し、bool を返す
        viewModel.ConfirmDiscardRequested += HandleConfirmDiscardRequested;
    }

    /// <summary>
    /// ViewModel から <see cref="RecoveryViewModel.RequestClose"/> イベントで
    /// 「閉じる」通知を受けた時のハンドラ。
    /// </summary>
    private void HandleRequestClose(bool dialogResult)
    {
        _closedByOk = dialogResult;
        DialogResult = dialogResult;
        Close();
    }

    /// <summary>
    /// ViewModel から <see cref="RecoveryViewModel.ConfirmDiscardRequested"/> イベントで
    /// 破棄確認要求を受けた時のハンドラ。
    /// MessageBox を表示し、ユーザーの回答を返す。
    /// </summary>
    /// <returns>ユーザーが「はい」を選んだら true、それ以外は false。</returns>
    private bool HandleConfirmDiscardRequested()
    {
        var result = MessageBox.Show(
            "本当に記録を破棄しますか？\n\nこの操作は取り消せません。",
            "破棄の確認",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }

    /// <summary>
    /// × ボタンや Alt+F4 での閉じる操作をブロックする。
    /// OK ボタン経由でのみ閉じられる (判断強制 UI)。
    /// </summary>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_closedByOk)
        {
            // × ボタン等での閉じる操作をキャンセル
            e.Cancel = true;
            MessageBox.Show(
                "リカバリ処理の選択が必要です。\n\nいずれかの選択肢を選び「OK」を押してください。",
                "選択が必要",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}