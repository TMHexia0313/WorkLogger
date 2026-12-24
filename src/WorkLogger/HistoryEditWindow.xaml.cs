using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 履歴編集ウィンドウ (Phase 3-C)。
/// </summary>
/// <remarks>
/// 日付選択 + CRUD の履歴管理画面。MVVM。
/// 保存時は全書き換え + バックアップ (ADR-0025)。
/// </remarks>
public partial class HistoryEditWindow : Window
{
    public HistoryEditViewModel ViewModel { get; }

    public HistoryEditWindow(HistoryEditViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // イベント購読
        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestConfirmDelete += HandleRequestConfirmDelete;
        viewModel.RequestConfirmReturnToUnsent += message => MessageBox.Show(this, message,
            "未送信に戻す確認", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;

        Closing += (_, e) => e.Cancel = viewModel.IsSaving;

        // Loaded で初回読み込み (今日のエントリ)
        Loaded += async (s, e) => await viewModel.LoadEntriesAsync();
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    private bool HandleRequestConfirmDelete(string message)
    {
        var result = MessageBox.Show(
            message, "削除の確認",
            MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No);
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
    /// 時刻入力 ComboBox で数字以外をブロックする (Phase 3-C)。
    /// </summary>
    /// <remarks>
    /// HH/MM 分離により : 不要。数字のみ許可。
    /// IsEditable ComboBox なので選択も入力も可能 (ハイブリッド)。
    /// 範囲チェック (0-23, 0-59) は保存時に実施 (2 段防御)。
    /// </remarks>
    private void TimeTextBox_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }
}
