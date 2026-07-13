using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// スマホ記録の取り込みウィンドウ (Phase 8)。
/// </summary>
/// <remarks>
/// Teams テキストを貼り付け → 解析 → プロジェクト・作業分類を紐付け → JSONL 取り込み。
/// </remarks>
public partial class ImportWindow : Window
{
    public ImportViewModel ViewModel { get; }

    public ImportWindow(ImportViewModel viewModel)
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