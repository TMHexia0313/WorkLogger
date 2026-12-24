using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// Redmine 作業時間送信ウィンドウ (Phase 7)。
/// </summary>
/// <remarks>
/// 未同期の作業を集計 → activity 選択 → 確認 → time_entries に送信。
/// 本番書き込みのため送信前に確認ダイアログ。
/// </remarks>
public partial class RedmineSubmitWindow : Window
{
    public RedmineSubmitViewModel ViewModel { get; }

    public RedmineSubmitWindow(RedmineSubmitViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        Closing += (_, e) => e.Cancel = !viewModel.IsIdle;
        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestConfirmSubmit += HandleRequestConfirmSubmit;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    /// <summary>
    /// 送信確認 (本番書き込み、慎重に)。
    /// </summary>
    private bool HandleRequestConfirmSubmit(string message)
    {
        var result = MessageBox.Show(
            message, "送信確認",
            MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No);  // デフォルト No (誤送信防止)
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
}