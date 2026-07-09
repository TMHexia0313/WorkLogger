using System.IO;

namespace WorkLogger.Services;

/// <summary>
/// ログ (稼働データ) の保存先変更時のデータ移行を担うサービス (Phase 3-A、ADR-0023)。
/// </summary>
/// <remarks>
/// <para>
/// 設定画面で LogsDirectory を変更した際、旧フォルダの *.jsonl を
/// 新フォルダにコピーする。移動ではなくコピー (元ファイル保持、安全性優先)。
/// </para>
/// <para>
/// Hexia の設計判断: 「元ファイルは残っていたほうが無難」
/// - 移動 (Move): 失敗時にデータロスのリスク
/// - コピー (Copy): 元データ保持、失敗してもロールバック可能
/// </para>
/// </remarks>
public class LogsMigrationService
{
    /// <summary>
    /// 移行結果を表す。
    /// </summary>
    /// <param name="Success">移行が成功したか。</param>
    /// <param name="CopiedFileCount">コピーしたファイル数。</param>
    /// <param name="SkippedFileCount">既存のためスキップしたファイル数。</param>
    /// <param name="ErrorMessage">エラーメッセージ (成功時は null)。</param>
    public record MigrationResult(
        bool Success,
        int CopiedFileCount,
        int SkippedFileCount,
        string? ErrorMessage
    );

    /// <summary>
    /// 旧ログフォルダから新ログフォルダへ *.jsonl をコピーする。
    /// </summary>
    /// <param name="sourceDirectory">コピー元 (旧 LogsDirectory)。</param>
    /// <param name="destinationDirectory">コピー先 (新 LogsDirectory)。</param>
    /// <param name="overwrite">既存ファイルを上書きするか。false なら既存はスキップ。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>移行結果。</returns>
    public async Task<MigrationResult> MigrateAsync(
        string sourceDirectory,
        string destinationDirectory,
        bool overwrite,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // コピー元が存在しない場合は「移行不要」として成功扱い
            if (!Directory.Exists(sourceDirectory))
            {
                return new MigrationResult(
                    Success: true,
                    CopiedFileCount: 0,
                    SkippedFileCount: 0,
                    ErrorMessage: null);
            }

            // コピー先を作成 (存在保証)
            Directory.CreateDirectory(destinationDirectory);

            // *.jsonl ファイルを列挙
            var jsonlFiles = Directory.GetFiles(sourceDirectory, "*.jsonl");

            int copied = 0;
            int skipped = 0;

            foreach (var sourceFile in jsonlFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var fileName = Path.GetFileName(sourceFile);
                var destFile = Path.Combine(destinationDirectory, fileName);

                // 既存ファイルの扱い
                if (File.Exists(destFile) && !overwrite)
                {
                    skipped++;
                    continue;
                }

                // コピー実行 (非同期でファイル読み書き)
                await CopyFileAsync(sourceFile, destFile, cancellationToken);
                copied++;
            }

            return new MigrationResult(
                Success: true,
                CopiedFileCount: copied,
                SkippedFileCount: skipped,
                ErrorMessage: null);
        }
        catch (OperationCanceledException)
        {
            return new MigrationResult(false, 0, 0, "移行がキャンセルされました。");
        }
        catch (Exception ex)
        {
            return new MigrationResult(
                Success: false,
                CopiedFileCount: 0,
                SkippedFileCount: 0,
                ErrorMessage: $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// ファイルを非同期でコピーする (元ファイルは保持)。
    /// </summary>
    private static async Task CopyFileAsync(
        string sourceFile,
        string destFile,
        CancellationToken cancellationToken)
    {
        using var sourceStream = new FileStream(
            sourceFile, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, useAsync: true);

        using var destStream = new FileStream(
            destFile, FileMode.Create, FileAccess.Write, FileShare.None,
            bufferSize: 4096, useAsync: true);

        await sourceStream.CopyToAsync(destStream, cancellationToken);
    }
}