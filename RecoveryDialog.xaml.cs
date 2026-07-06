using System.ComponentModel;
using System.Windows;
using WorkLogger.Models;

namespace WorkLogger;

/// <summary>
/// 未終了エントリ検出時のリカバリダイアログ。
/// </summary>
/// <remarks>
/// <para>
/// 4 択のリカバリ選択肢をユーザーに提示する (ADR-0017)。
/// キャンセル・閉じるボタンは無効 (必ず 4 択のいずれかを選択させる)。
/// </para>
/// </remarks>
public partial class RecoveryDialog : Window
{
    /// <summary>ユーザーが選択したリカバリ方法。</summary>
    public RecoveryChoice SelectedChoice { get; private set; } = RecoveryChoice.EndAtSavedTime;

    /// <summary>OK ボタン押下フラグ (Closing イベントで判定用)。</summary>
    private bool _okConfirmed = false;

    public RecoveryDialog(CurrentEntryState state)
    {
        InitializeComponent();
        DisplayStateInfo(state);
    }

    private void DisplayStateInfo(CurrentEntryState state)
    {
        // 業務情報
        if (state.BusinessEntry is not null)
        {
            var start = state.BusinessEntry.StartTime;
            businessInfoText.Text = $"進行中の業務: {start:yyyy-MM-dd HH:mm} 開始";
        }
        else
        {
            businessInfoText.Text = "進行中の業務: (なし)";
        }

        // 作業情報
        if (state.WorkEntry is not null)
        {
            var work = state.WorkEntry;
            workInfoText.Text = $"進行中の作業: {work.Description ?? "(内容なし)"} ({work.StartTime:HH:mm} 開始)";
        }
        else
        {
            workInfoText.Text = "進行中の作業: (なし)";
        }

        savedAtInfoText.Text = $"最終保存: {state.SavedAt:yyyy-MM-dd HH:mm:ss}";
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        // 選択されたラジオボタンから RecoveryChoice を決定
        if (endAtSavedTimeRadio.IsChecked == true)
        {
            SelectedChoice = RecoveryChoice.EndAtSavedTime;
        }
        else if (endAtNowRadio.IsChecked == true)
        {
            SelectedChoice = RecoveryChoice.EndAtNow;
        }
        else if (restoreRadio.IsChecked == true)
        {
            SelectedChoice = RecoveryChoice.Restore;
        }
        else if (discardRadio.IsChecked == true)
        {
            // 破棄の場合は追加確認
            var confirmResult = MessageBox.Show(
                "本当に記録を破棄しますか？\n\nこの操作は取り消せません。",
                "破棄の確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (confirmResult != MessageBoxResult.Yes)
            {
                return;  // ダイアログは開いたまま
            }
            SelectedChoice = RecoveryChoice.Discard;
        }

        _okConfirmed = true;
        DialogResult = true;
    }

    /// <summary>
    /// Window の閉じる操作 (× ボタン、Alt+F4) をブロックする。
    /// OK ボタン以外での終了を許可しない。
    /// </summary>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_okConfirmed)
        {
            MessageBox.Show(
                "リカバリ処理を選択してください。\n必ずいずれかの選択肢を選び「OK」を押してください。",
                "選択が必要です",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            e.Cancel = true;  // 閉じるをキャンセル
        }
    }
}