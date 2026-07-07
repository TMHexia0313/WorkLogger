using System.ComponentModel;
using System.Windows;
using WorkLogger.Models;

namespace WorkLogger;

/// <summary>
/// 業務日跨ぎ検出時の 3 択ダイアログ。
/// </summary>
/// <remarks>
/// <para>
/// 前日の業務終了が完了していない状態で新しい業務日に起動した際に表示される。
/// </para>
/// <para>
/// RecoveryDialog と同じ「判断を強制する UI」の思想:
/// - キャンセルボタンなし
/// - × ボタン + Alt+F4 を block
/// - 必ず 3 択のいずれかを選択させる
/// </para>
/// </remarks>
public partial class BusinessDayDialog : Window
{
    /// <summary>ユーザーが選択した処理方法。</summary>
    public BusinessDayChoice SelectedChoice { get; private set; } = BusinessDayChoice.EndYesterdayAt2359;

    /// <summary>OK ボタン押下フラグ (Closing イベントで判定用)。</summary>
    private bool _okConfirmed = false;

    public BusinessDayDialog(
        WorkEntry previousBusinessEntry,
        DateTimeOffset savedAt,
        DateOnly currentBusinessDate)
    {
        InitializeComponent();
        DisplayInfo(previousBusinessEntry, savedAt, currentBusinessDate);
    }

    /// <summary>
    /// 情報エリアに状態を表示する。
    /// </summary>
    private void DisplayInfo(
        WorkEntry previousBusinessEntry,
        DateTimeOffset savedAt,
        DateOnly currentBusinessDate)
    {
        previousBusinessDateText.Text = $"前回の業務日: {previousBusinessEntry.BusinessDate:yyyy-MM-dd}";
        businessStartText.Text = $"業務開始: {previousBusinessEntry.StartTime:yyyy-MM-dd HH:mm}";
        savedAtText.Text = $"最終保存: {savedAt:yyyy-MM-dd HH:mm:ss}";
        currentBusinessDateText.Text = $"現在の業務日: {currentBusinessDate:yyyy-MM-dd}";
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (endAt2359Radio.IsChecked == true)
        {
            SelectedChoice = BusinessDayChoice.EndYesterdayAt2359;
        }
        else if (endAt2200Radio.IsChecked == true)
        {
            SelectedChoice = BusinessDayChoice.EndYesterdayAt2200;
        }
        else if (continueRadio.IsChecked == true)
        {
            SelectedChoice = BusinessDayChoice.ContinueAsYesterday;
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
                "業務日の処理を選択してください。\n必ずいずれかの選択肢を選び「OK」を押してください。",
                "選択が必要です",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            e.Cancel = true;
        }
    }
}