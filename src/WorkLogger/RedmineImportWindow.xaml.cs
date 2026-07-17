using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// Redmine プロジェクト取得ウィンドウ (Phase 6-D)。
/// </summary>
/// <remarks>
/// Redmine から全プロジェクト取得 → チェックボックス選択 →
/// WorkLogger の projects.json にマージ保存。
/// </remarks>
public partial class RedmineImportWindow : Window
{
    public RedmineImportViewModel ViewModel { get; }

    public RedmineImportWindow(RedmineImportViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    private void HandleRequestShowInfo(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void HandleRequestShowError(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}