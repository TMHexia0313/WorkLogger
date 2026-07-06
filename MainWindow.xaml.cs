using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Encodings.Web;
using System.Windows;
using WorkLogger.Models;

namespace WorkLogger;

/// <summary>
/// メインウィンドウ。
/// </summary>
/// <remarks>
/// Phase 1 実装中は S1 の JSON シリアライズ実験用の一時コードを含む。
/// 実験完了後にクリーンアップ予定。
/// </remarks>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // ─────────────────────────────────────
        // S1-5: JSON シリアライズ実験
        // ─────────────────────────────────────
        RunJsonExperiment();
    }

    /// <summary>
    /// WorkEntry を JSON にシリアライズしてみる実験。
    /// </summary>
    private void RunJsonExperiment()
    {
        // 実験用の WorkEntry を1つ作成
        var entry = new WorkEntry(
            Id: Guid.NewGuid(),
            Type: EntryType.Work,
            BusinessDate: DateOnly.FromDateTime(DateTime.Now),
            StartTime: DateTimeOffset.Now,
            EndTime: null,
            Description: "JSONシリアライズ実験",
            ProjectId: "internal",
            ActivityCategory: "検証",
            RedmineIssueId: null,
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: "エラーが出るか確認"
        );

        // JSON シリアライザのオプション
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,                                       // 見やすく整形
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,           // camelCase
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,       // 日本語をエスケープしない
            Converters =
            {
                new JsonStringEnumConverter(),                            // Enum を文字列で
                new DateTimeOffsetJsonConverter()
            }
        };

        try
        {
            // ★ ここで例外が出る想定（DateOnly 未対応のため）★
            string json = JsonSerializer.Serialize(entry, options);
            MessageBox.Show(json, "JSON シリアライズ結果");
        }
        catch (Exception ex)
        {
            // エラーが出たら、それを見て理解する
            MessageBox.Show(
                $"例外の型: {ex.GetType().FullName}\n\n" +
                $"メッセージ: {ex.Message}\n\n" +
                $"内部例外: {ex.InnerException?.Message ?? "(なし)"}",
                "エラーが発生しました");
        }
    }
}