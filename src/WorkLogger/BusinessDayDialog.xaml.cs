using System.ComponentModel;
using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 業務日跨ぎダイアログ (Phase 2.3-5 で MVVM 化)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 (S9-6) では約 80 行のコードビハインドで
/// 3 択の RadioButton 判定・× ボタン block・状態情報表示を実装していた。
/// Phase 2.3-5 で <see cref="BusinessDayViewModel"/> に UI ロジックを集約し、
/// このコードビハインドは最小化する。
/// </para>
/// <para>
/// 「判断強制 UI」の思想は継続 (RecoveryDialog と同じ):
/// - キャンセルボタンなし
/// - × ボタン block (Window.Closing で無効化)
/// - 必ず 3 択のいずれかを選んで OK
/// </para>
/// <para>
/// RecoveryDialog との差分:
/// - 破棄選択肢がないため、破棄確認 MessageBox は不要
/// - ConfirmDiscardRequested イベントの購読も不要
/// </para>
/// </remarks>
public partial class BusinessDayDialog : Window
{
    /// <summary>この Dialog の ViewModel (呼び出し元が結果を取得する用)。</summary>
    public BusinessDayViewModel ViewModel { get; }

    /// <summary>OK ボタンで正常に閉じたか (× ボタン block 用フラグ)。</summary>
    private bool _closedByOk;

    public BusinessDayDialog(BusinessDayViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // ViewModel からの「閉じる」要求を購読 (疎結合)
        viewModel.RequestClose += HandleRequestClose;
    }

    /// <summary>
    /// ViewModel から <see cref="BusinessDayViewModel.RequestClose"/> イベントで
    /// 「閉じる」通知を受けた時のハンドラ。
    /// </summary>
    private void HandleRequestClose(bool dialogResult)
    {
        _closedByOk = dialogResult;
        DialogResult = dialogResult;
        Close();
    }

    /// <summary>
    /// × ボタンや Alt+F4 での閉じる操作をブロックする。
    /// OK ボタン経由でのみ閉じられる (判断強制 UI)。
    /// </summary>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_closedByOk)
        {
            e.Cancel = true;
            MessageBox.Show(
                "業務日跨ぎの処理選択が必要です。\n\nいずれかの選択肢を選び「OK」を押してください。",
                "選択が必要",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}