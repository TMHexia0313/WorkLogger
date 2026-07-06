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
/// Phase 1 実装中は S2 の JSONL 永続化実験用の一時コードを含む。
/// 実験完了後にクリーンアップ予定。
/// </remarks>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // ─────────────────────────────────────
        // S2: JSONL 永続化実験
        // ─────────────────────────────────────
        // async void はイベントハンドラ相当なので許容 (Part 5 の例外ケース)
        _ = RunStorageExperimentAsync();
    }

    /// <summary>
    /// JsonLinesStorage を使ってファイルへの書き込み・読み込みを検証する実験。
    /// </summary>
    private async Task RunStorageExperimentAsync()
    {
        try
        {
            var storage = new JsonLinesStorage();

            // ─── 書き込み ───
            var now = DateTimeOffset.Now;
            var businessDate = DateOnly.FromDateTime(now.DateTime);

            var entry1 = new WorkEntry(
                Id: Guid.NewGuid(),
                Type: EntryType.BusinessStart,
                BusinessDate: businessDate,
                StartTime: now,
                EndTime: null,
                Description: null,
                ProjectId: null,
                ActivityCategory: null,
                RedmineIssueId: null,
                SyncedToRedmine: false,
                IsBackground: false,
                Notes: null
            );

            var entry2 = new WorkEntry(
                Id: Guid.NewGuid(),
                Type: EntryType.Work,
                BusinessDate: businessDate,
                StartTime: now.AddMinutes(1),
                EndTime: now.AddMinutes(31),
                Description: "S2 永続化テスト作業",
                ProjectId: "internal",
                ActivityCategory: "検証",
                RedmineIssueId: null,
                SyncedToRedmine: false,
                IsBackground: false,
                Notes: "JsonLinesStorage 動作確認"
            );

            await storage.AppendAsync(entry1);
            await storage.AppendAsync(entry2);

            // ─── 読み込み ───
            var loaded = await storage.ReadByBusinessDateAsync(businessDate);

            // ─── 結果表示 ───
            var sb = new StringBuilder();
            sb.AppendLine($"書き込み完了！");
            sb.AppendLine($"読み込んだエントリ数: {loaded.Count}");
            sb.AppendLine();

            foreach (var entry in loaded)
            {
                sb.AppendLine($"[{entry.Type}] {entry.StartTime:HH:mm:ss}");
                sb.AppendLine($"  Description: {entry.Description ?? "(なし)"}");
                sb.AppendLine($"  Project: {entry.ProjectId ?? "(なし)"} / {entry.ActivityCategory ?? "(なし)"}");
                sb.AppendLine();
            }

            // ファイルパスも表示（実物を確認するため）
            var fileName = $"{businessDate:yyyy-MM}.jsonl";
            var fullPath = Path.GetFullPath(Path.Combine("./data/logs", fileName));
            sb.AppendLine($"ファイル位置: {fullPath}");

            MessageBox.Show(sb.ToString(), "S2 永続化実験結果");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"例外の型: {ex.GetType().FullName}\n\n" +
                $"メッセージ: {ex.Message}\n\n" +
                $"内部例外: {ex.InnerException?.Message ?? "(なし)"}\n\n" +
                $"スタックトレース:\n{ex.StackTrace}",
                "エラーが発生しました");
        }
    }
}