using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 稼働時間集計ウィンドウ (Phase 2.3-6 で MVVM 化)。
/// </summary>
/// <remarks>
/// <para>
/// Phase 2.2 段階 2 (集計 UI) と 段階 3 (Excel エクスポート) のコードビハインドを
/// MVVM 化。UI ロジックは <see cref="SummaryViewModel"/> に集約。
/// </para>
/// <para>
/// このコードビハインドは以下の 3 つの責務のみを持つ:
/// - DataContext 設定
/// - View 固有の関心事 (SaveFileDialog, MessageBox) の実行
/// - Loaded 時の初回集計
/// </para>
/// </remarks>
public partial class SummaryWindow : Window
{
    /// <summary>この Window の ViewModel (呼び出し元は不要、参考用)。</summary>
    public SummaryViewModel ViewModel { get; }

    public SummaryWindow(SummaryViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // ViewModel からの「保存先を選んで」要求を購読 (SaveFileDialog を View 側で表示)
        viewModel.RequestSaveFileName += HandleRequestSaveFileName;

        // ViewModel からの「ファイルを開く?」要求を購読 (MessageBox で確認)
        viewModel.RequestOpenFile += HandleRequestOpenFile;

        // Loaded 時に初回集計を実行 (今月のデータを表示)
        Loaded += async (s, e) => await viewModel.LoadMonthCommand.ExecuteAsync(null);
    }

    /// <summary>
    /// ViewModel から「Excel の保存先を選んで」要求を受けた時のハンドラ。
    /// SaveFileDialog を表示し、選ばれたパスを返す (キャンセルなら null)。
    /// </summary>
    /// <param name="defaultFileName">デフォルトのファイル名。</param>
    /// <returns>選ばれたファイルパス。キャンセル時は null。</returns>
    private string? HandleRequestSaveFileName(string defaultFileName)
    {
        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Excel ファイルの保存先を選択",
            FileName = defaultFileName,
            Filter = "Excel ファイル (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx"
        };

        var result = saveDialog.ShowDialog(this);
        return result == true ? saveDialog.FileName : null;
    }

    /// <summary>
    /// ViewModel から「Excel エクスポート完了、ファイルを開く?」要求を受けた時のハンドラ。
    /// MessageBox を表示し、ユーザーの回答を返す。
    /// </summary>
    /// <param name="filePath">エクスポートされたファイルのパス。</param>
    /// <returns>「はい」なら true。</returns>
    private bool HandleRequestOpenFile(string filePath)
    {
        var result = MessageBox.Show(
            $"Excel エクスポートが完了しました。\n\nファイル: {filePath}\n\nファイルを開きますか?",
            "エクスポート完了",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information,
            MessageBoxResult.Yes);

        return result == MessageBoxResult.Yes;
    }

    /// <summary>
    /// 「閉じる」ボタン押下時のハンドラ (View 固有、Command 化しない)。
    /// </summary>
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}