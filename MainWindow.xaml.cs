using System.Collections.Generic;
using System.Windows;

namespace WorkLogger;

/// <summary>
/// メインウィンドウ。
/// </summary>
/// <remarks>
/// Phase 1 実装中。S5 では UI 骨組みのみ、状態機械との接続は S6 で対応予定。
/// </remarks>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // S5-5: ハードコードのサンプルデータで履歴表示を確認
        LoadSampleHistory();
    }

    /// <summary>
    /// 履歴リストにハードコードのサンプルデータを流し込む (S5 検証用)。
    /// </summary>
    /// <remarks>
    /// S6 で TimeTracker + JsonLinesStorage 連携に置き換え予定。
    /// </remarks>
    private void LoadSampleHistory()
    {
        var samples = new List<HistoryDisplayItem>
        {
            new()
            {
                TimeRange = "09:00-10:30",
                Duration = "(1.5h)",
                Description = "ACLリセットツール開発",
                ProjectAndActivity = "[社内業務] / [開発]"
            },
            new()
            {
                TimeRange = "10:30-11:00",
                Duration = "(0.5h)",
                Description = "朝会",
                ProjectAndActivity = "[社内業務] / [会議]"
            },
            new()
            {
                TimeRange = "11:00-12:00",
                Duration = "(1.0h)",
                Description = "メール対応",
                ProjectAndActivity = "[社内業務] / [メール対応]"
            }
        };

        historyList.ItemsSource = samples;
    }
}