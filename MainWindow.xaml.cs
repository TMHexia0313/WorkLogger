using System.IO;
using System.Text;
using System.Windows;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger;

/// <summary>
/// メインウィンドウ。
/// </summary>
/// <remarks>
/// Phase 1 実装中は S4 の状態機械実験用の一時コードを含む。
/// 実験完了後にクリーンアップ予定。
/// </remarks>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // ─────────────────────────────────────
        // S4: 状態機械 (TimeTracker) 動作確認実験
        // ─────────────────────────────────────
        _ = RunTimeTrackerExperimentAsync();
    }

    /// <summary>
    /// TimeTracker の状態遷移と永続化を検証する実験。
    /// </summary>
    private async Task RunTimeTrackerExperimentAsync()
    {
        var sb = new StringBuilder();

        try
        {
            // ─── 準備: 設定 + サービス初期化 ───
            var configLoader = new AppConfigLoader();
            var config = await configLoader.LoadAsync();
            var storage = new JsonLinesStorage(config.DataDirectory);
            var tracker = new TimeTracker(storage);

            sb.AppendLine("=== 初期状態 ===");
            sb.AppendLine($"State: {tracker.State}");
            sb.AppendLine($"CurrentBusinessEntry: {(tracker.CurrentBusinessEntry is null ? "null" : "あり")}");
            sb.AppendLine($"CurrentWorkEntry: {(tracker.CurrentWorkEntry is null ? "null" : "あり")}");
            sb.AppendLine();

            // ─── 1. 業務開始 (Idle → Ready) ───
            await tracker.StartBusinessAsync();
            sb.AppendLine("=== StartBusinessAsync() 後 ===");
            sb.AppendLine($"State: {tracker.State}");
            sb.AppendLine($"CurrentBusinessEntry: {(tracker.CurrentBusinessEntry is null ? "null" : $"あり (StartTime: {tracker.CurrentBusinessEntry.StartTime:HH:mm:ss})")}");
            sb.AppendLine();

            // ─── 2. 作業開始 (Ready → Recording) ───
            await tracker.StartTaskAsync(
                description: "S4 状態機械実験",
                projectId: "internal",
                activityCategory: "検証",
                notes: "TimeTracker 動作確認"
            );
            sb.AppendLine("=== StartTaskAsync() 後 ===");
            sb.AppendLine($"State: {tracker.State}");
            sb.AppendLine($"CurrentWorkEntry: {(tracker.CurrentWorkEntry is null ? "null" : $"あり ({tracker.CurrentWorkEntry.Description})")}");
            sb.AppendLine();

            // ─── 3. 不正遷移の検証: Recording 状態で StartTaskAsync 呼ぶ ───
            sb.AppendLine("=== 不正遷移テスト: Recording 状態で StartTaskAsync ===");
            try
            {
                await tracker.StartTaskAsync(
                    description: "二重作業",
                    projectId: "internal",
                    activityCategory: "その他"
                );
                sb.AppendLine("⚠ 例外が発生しませんでした（想定外）");
            }
            catch (InvalidOperationException ex)
            {
                sb.AppendLine($"✓ 期待通りの例外: {ex.Message}");
            }
            sb.AppendLine();

            // ─── 4. Recording 状態で EndBusinessAsync (ADR-0021 連鎖実行) ───
            sb.AppendLine("=== EndBusinessAsync() (Recording 状態、連鎖実行) ===");
            await tracker.EndBusinessAsync();
            sb.AppendLine($"State: {tracker.State}");
            sb.AppendLine($"CurrentBusinessEntry: {(tracker.CurrentBusinessEntry is null ? "null" : "あり")}");
            sb.AppendLine($"CurrentWorkEntry: {(tracker.CurrentWorkEntry is null ? "null" : "あり")}");
            sb.AppendLine();

            // ─── 5. JSONL ファイルの内容確認 ───
            var today = DateOnly.FromDateTime(DateTime.Now);
            var loaded = await storage.ReadByBusinessDateAsync(today);
            sb.AppendLine($"=== 今日の JSONL 内容 (計 {loaded.Count} 件) ===");
            foreach (var entry in loaded)
            {
                var duration = entry.Duration?.ToString(@"hh\:mm\:ss") ?? "(進行中)";
                sb.AppendLine($"[{entry.Type}] {entry.StartTime:HH:mm:ss} - {entry.EndTime:HH:mm:ss} ({duration})");
                if (entry.Description is not null)
                {
                    sb.AppendLine($"  {entry.Description}");
                }
            }
            sb.AppendLine();

            // ─── 6. Idle 状態で StartTaskAsync (追加の不正遷移テスト) ───
            sb.AppendLine("=== 不正遷移テスト: Idle 状態で StartTaskAsync ===");
            try
            {
                await tracker.StartTaskAsync(
                    description: "業務開始してないのに作業開始",
                    projectId: "internal",
                    activityCategory: "その他"
                );
                sb.AppendLine("⚠ 例外が発生しませんでした（想定外）");
            }
            catch (InvalidOperationException ex)
            {
                sb.AppendLine($"✓ 期待通りの例外: {ex.Message}");
            }

            MessageBox.Show(sb.ToString(), "S4 状態機械実験結果");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"予期しないエラー\n\n" +
                $"例外の型: {ex.GetType().FullName}\n" +
                $"メッセージ: {ex.Message}\n\n" +
                $"スタックトレース:\n{ex.StackTrace}\n\n" +
                $"これまでの出力:\n{sb}",
                "エラー");
        }
    }
}