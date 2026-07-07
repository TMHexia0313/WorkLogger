using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 作業開始ダイアログ (Phase 2.3-3 で MVVM 化)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 2.2 までは 130 行超のコードビハインドで
/// バリデーション・入力値管理・イベントハンドラを実装していた。
/// Phase 2.3-3 で <see cref="TaskStartViewModel"/> に UI ロジックを集約し、
/// このコードビハインドは最小化 (DataContext 設定 + ライフサイクル管理のみ)。
/// </para>
/// <para>
/// 呼び出し元 (MainWindow) は <see cref="ViewModel"/> プロパティ経由で
/// 入力結果 (SelectedProjectId, OutputDescription 等) を取得する。
/// </para>
/// </remarks>
public partial class TaskStartDialog : Window
{
    /// <summary>この Dialog の ViewModel (呼び出し元が結果を取得する用)。</summary>
    public TaskStartViewModel ViewModel { get; }

    public TaskStartDialog(TaskStartViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // ViewModel からの「閉じる」要求を購読 (疎結合)
        viewModel.RequestClose += HandleRequestClose;

        // 初期フォーカス (作業内容 TextBox に)
        Loaded += (s, e) => descriptionTextBox.Focus();
    }

    /// <summary>
    /// ViewModel から <see cref="TaskStartViewModel.RequestClose"/> イベントで
    /// 「閉じる」通知を受けた時のハンドラ。
    /// </summary>
    /// <param name="dialogResult">DialogResult (true=OK, false=Cancel)。</param>
    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }
}