using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 設定ウィンドウ (Phase 3-A)。
/// </summary>
/// <remarks>
/// config.json の設定項目を GUI で編集。MVVM 構成。
/// View 固有の関心事 (OpenFolderDialog, MessageBox) をイベント経由で担当。
/// </remarks>
public partial class SettingsWindow : Window
{
    public SettingsViewModel ViewModel { get; }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // イベント購読
        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestSelectFolder += HandleRequestSelectFolder;
        viewModel.RequestConfirmMigration += HandleRequestConfirmMigration;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    /// <summary>
    /// フォルダ選択ダイアログ (OpenFolderDialog、.NET 8+)。
    /// </summary>
    private string? HandleRequestSelectFolder(string initialPath)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "ログの保存先フォルダを選択",
            InitialDirectory = System.IO.Directory.Exists(initialPath)
                ? initialPath
                : System.IO.Directory.GetCurrentDirectory()
        };

        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    /// <summary>
    /// データコピーの確認 (Yes/No)。
    /// </summary>
    private bool HandleRequestConfirmMigration(string message)
    {
        var result = MessageBox.Show(
            message, "データコピーの確認",
            MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.Yes);
        return result == MessageBoxResult.Yes;
    }

    private void HandleRequestShowInfo(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void HandleRequestShowError(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// 数値入力 TextBox で数字以外の入力をブロックする (Phase 3-A)。
    /// </summary>
    /// <remarks>
    /// PreviewTextInput は "これから入力される文字" を検査し、
    /// e.Handled = true でブロックできる。
    /// これにより不正な文字が TextBox に入らず、int Binding の例外を防ぐ。
    /// (空文字は Backspace で作れるが、CanSave で弾く)
    /// </remarks>
    private void NumericTextBox_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        // 入力される文字が全て数字かチェック
        e.Handled = !e.Text.All(char.IsDigit);
    }
}