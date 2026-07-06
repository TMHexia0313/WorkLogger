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
    /// <summary>データディレクトリ（Phase 1 では固定）。</summary>
    private readonly string _dataDirectory;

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
    public JsonLinesStorage(string? dataDirectory = null)
    {
        _dataDirectory = dataDirectory ?? "./data";
        _logsDirectory = Path.Combine(_dataDirectory, "logs");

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
        results.Sort((a, b) => a.StartTime.CompareTo(b.StartTime));
        return results;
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