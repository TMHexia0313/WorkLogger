using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// アトミック書き込みパターンで current.json を管理する実装。
/// </summary>
/// <remarks>
/// <para>
/// 書き込み手順:
/// 1. current.json.tmp に新内容を書き込む
/// 2. 既存の current.json を current.json.bak にリネーム (退避)
/// 3. current.json.tmp を current.json にリネーム (正式化)
/// </para>
/// <para>
/// 読み込み手順:
/// 1. current.json が存在すれば、それを読む
/// 2. current.json が壊れていて .bak があれば、.bak を読む
/// 3. どちらもなければ null を返す (初回起動 or 正常終了後)
/// </para>
/// </remarks>
public class CurrentEntryJsonStorage : ICurrentEntryStorage
{
    private readonly string _mainPath;
    private readonly string _tempPath;
    private readonly string _bakPath;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// <see cref="CurrentEntryJsonStorage"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="dataDirectory">データディレクトリのパス。省略時は <c>./data</c>。</param>
    public CurrentEntryJsonStorage(string? dataDirectory = null)
    {
        var baseDir = dataDirectory ?? "./data";
        _mainPath = Path.Combine(baseDir, "current.json");
        _tempPath = Path.Combine(baseDir, "current.json.tmp");
        _bakPath = Path.Combine(baseDir, "current.json.bak");

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters =
            {
                new JsonStringEnumConverter(),
                new DateTimeOffsetJsonConverter()
            }
        };
    }

    /// <inheritdoc/>
    public async Task SaveAsync(CurrentEntryState state, CancellationToken cancellationToken = default)
    {
        // ディレクトリ存在保証
        Directory.CreateDirectory(Path.GetDirectoryName(_mainPath)!);

        // ─── ステップ 1: .tmp に新内容を書き込む ───
        var json = JsonSerializer.Serialize(state, _jsonOptions);
        await File.WriteAllTextAsync(
            _tempPath,
            json,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);

        // ─── ステップ 2: 既存の .json を .bak にリネーム ───
        if (File.Exists(_mainPath))
        {
            // 既存の .bak があれば削除 (上書き)
            if (File.Exists(_bakPath))
            {
                File.Delete(_bakPath);
            }
            File.Move(_mainPath, _bakPath);
        }

        // ─── ステップ 3: .tmp を .json にリネーム (正式化) ───
        File.Move(_tempPath, _mainPath);
    }

    /// <inheritdoc/>
    public async Task<CurrentEntryState?> LoadAsync(CancellationToken cancellationToken = default)
    {
        // ─── メインファイルを試す ───
        var state = await TryLoadFromAsync(_mainPath, cancellationToken);
        if (state is not null)
        {
            return state;
        }

        // ─── メインが壊れているか未存在なら .bak を試す ───
        var bakState = await TryLoadFromAsync(_bakPath, cancellationToken);
        if (bakState is not null)
        {
            // .bak から復旧できた: 警告としてログ出力 (デバッグ用)
            System.Diagnostics.Debug.WriteLine(
                "[CurrentEntryJsonStorage] .bak から復旧しました。前回の書き込みが未完了だった可能性があります。");
            return bakState;
        }

        // ─── どちらもなければ null ───
        return null;
    }

    /// <inheritdoc/>
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(_mainPath))
        {
            File.Delete(_mainPath);
        }
        if (File.Exists(_tempPath))
        {
            File.Delete(_tempPath);
        }
        if (File.Exists(_bakPath))
        {
            File.Delete(_bakPath);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// 指定パスから CurrentEntryState を読み込む。
    /// ファイル未存在、パース失敗、内容不正の場合は null を返す。
    /// </summary>
    private async Task<CurrentEntryState?> TryLoadFromAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(path, cancellationToken);
            var state = JsonSerializer.Deserialize<CurrentEntryState>(json, _jsonOptions);
            return state;
        }
        catch (JsonException)
        {
            // JSON パース失敗 → null を返して呼び出し側に判断させる
            return null;
        }
        catch (IOException)
        {
            // ファイル I/O エラー → null
            return null;
        }
    }
}