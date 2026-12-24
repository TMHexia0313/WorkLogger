using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// JSON Lines 形式で稼働記録を永続化するストレージサービス。
/// </summary>
/// <remarks>
/// <para>
/// 月次ファイル (<c>logs/YYYY-MM.jsonl</c>) に業務日単位で追記する (ADR-0013)。
/// 追記オンリー設計により、書き込み中のクラッシュにも耐性がある (ADR-0003)。
/// </para>
/// <para>
/// Phase 1 現在、データディレクトリは <c>./data/logs/</c> 固定。
/// S3 で <c>config.json</c> からの読み込みに拡張予定。
/// </para>
/// </remarks>
public class JsonLinesStorage : IStorageService
{
    /// <summary>ログファイル格納ディレクトリ。</summary>
    private readonly string _logsDirectory;

    /// <summary>JSON シリアライザ設定（ADR-0019 準拠）。</summary>
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// <see cref="JsonLinesStorage"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="dataDirectory">
    /// データディレクトリのパス。省略時は <c>./data</c>。
    /// </param>
    public JsonLinesStorage(string? logsDirectory = null)
    {
        _logsDirectory = logsDirectory ?? "./data/logs";

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false,                                 // JSONL は 1 行 1 エントリ
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 日本語エスケープ回避
            Converters =
            {
                new JsonStringEnumConverter(),
                new DateTimeOffsetJsonConverter()
            }
        };
    }

    /// <inheritdoc/>
    public async Task AppendAsync(WorkEntry entry, CancellationToken cancellationToken = default)
    {
        await WriteLock.WaitAsync(cancellationToken);
        try
        {
            // ログディレクトリを存在保証
            Directory.CreateDirectory(_logsDirectory);

            // 業務日から対象ファイルを決定
            string filePath = GetLogFilePath(entry.BusinessDate);

            // JSON にシリアライズ
            string json = JsonSerializer.Serialize(entry, _jsonOptions);

            // 改行を付けて追記（UTF-8、BOMなし）
            await File.AppendAllTextAsync(
                filePath,
                json + Environment.NewLine,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
        DateOnly businessDate,
        CancellationToken cancellationToken = default)
    {
        string filePath = GetLogFilePath(businessDate);

        if (!File.Exists(filePath))
        {
            return Array.Empty<WorkEntry>();
        }

        var results = new List<WorkEntry>();
        string[] lines = await File.ReadAllLinesAsync(filePath, cancellationToken);

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var entry = JsonSerializer.Deserialize<WorkEntry>(line, _jsonOptions);
            if (entry is not null && entry.BusinessDate == businessDate)
            {
                results.Add(entry);
            }
        }

        // 開始時刻の昇順でソート
        return results.OrderBy(e => e.StartTime).ToList();
    }

    public Task<int?> CountPendingOutsideAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
        => Task.Run<int?>(() =>
        {
            var attempts = new HashSet<Guid>();
            try
            {
                // 月次ファイルを各1回だけ走査する。.bak や置換中の一時ファイルは対象外。
                foreach (var path in Directory.EnumerateFiles(_logsDirectory, "????-??.jsonl"))
                {
                    if (!DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(path) + "-01",
                        "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out _)) continue;

                    foreach (var line in File.ReadLines(path))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (!line.Contains("\"pendingSubmission\"", StringComparison.Ordinal)) continue;
                        var entry = JsonSerializer.Deserialize<WorkEntry>(line, _jsonOptions);
                        if (entry?.PendingSubmission is { } pending &&
                            (entry.BusinessDate < from || entry.BusinessDate > to))
                            attempts.Add(pending.AttemptId);
                    }
                }
                return attempts.Count;
            }
            catch (DirectoryNotFoundException)
            {
                return 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                // 過去ログの読み取り失敗で期間内の照合・送信を止めない。
                return null;
            }
        }, ct);

    // 同一プロセスの追記と月次置換を直列化。読み込み中の UI は待たせない。
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public Task OverwriteByBusinessDateAsync(DateOnly businessDate,
        IReadOnlyList<WorkEntry> entries, CancellationToken cancellationToken = default)
        => ReplaceDayAsync(businessDate, null, entries, cancellationToken);

    public Task OverwriteIfUnchangedAsync(DateOnly day, IReadOnlyList<WorkEntry> expected,
        IReadOnlyList<WorkEntry> entries, CancellationToken ct = default)
        => ReplaceDayAsync(day, expected, entries, ct);

    private async Task ReplaceDayAsync(DateOnly day, IReadOnlyList<WorkEntry>? expected,
        IReadOnlyList<WorkEntry> entries, CancellationToken ct)
    {
        var replacement = entries.ToArray();
        if (replacement.Any(e => e.BusinessDate != day))
            throw new ArgumentException("別の業務日の記録が含まれています。", nameof(entries));

        await WriteLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Flush(true) とファイル置換は同期 API のため UI スレッド外で行う。
            await Task.Run(() => ReplaceDay(day, expected, replacement, ct), ct).ConfigureAwait(false);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private void ReplaceDay(DateOnly day, IReadOnlyList<WorkEntry>? expected,
        WorkEntry[] replacement, CancellationToken ct)
    {
        Directory.CreateDirectory(_logsDirectory);
        var path = GetLogFilePath(day);
        var existing = new List<WorkEntry>();
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                existing.Add(JsonSerializer.Deserialize<WorkEntry>(line, _jsonOptions)
                    ?? throw new JsonException("履歴に無効な行があります。"));
            }
        }
        catch (FileNotFoundException)
        {
            // 初回保存
        }

        var current = existing.Where(e => e.BusinessDate == day).OrderBy(e => e.StartTime);
        if (expected != null && !current.SequenceEqual(expected))
            throw new IOException("履歴が更新されました。再読み込みしてください。");

        var updated = existing.Where(e => e.BusinessDate != day).Concat(replacement).OrderBy(e => e.StartTime);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var stream = File.Create(temp))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
                {
                    foreach (var entry in updated)
                    {
                        ct.ThrowIfCancellationRequested();
                        writer.WriteLine(JsonSerializer.Serialize(entry, _jsonOptions));
                    }
                }
                stream.Flush(flushToDisk: true);
            }
            ct.ThrowIfCancellationRequested();
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>
    /// 業務日から対象のログファイルパスを取得する。
    /// </summary>
    /// <param name="businessDate">業務日。</param>
    /// <returns><c>logs/YYYY-MM.jsonl</c> の完全パス。</returns>
    private string GetLogFilePath(DateOnly businessDate)
    {
        string fileName = $"{businessDate:yyyy-MM}.jsonl";
        return Path.Combine(_logsDirectory, fileName);
    }
}