using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using WorkLogger.Models.Backup;

namespace WorkLogger.Services;

/// <summary>
/// バックアップの ZIP エクスポート/インポートを担う I/O サービス (v1.3.0, ADR-0024)。
/// </summary>
/// <remarks>
/// 判断ロジックは <see cref="BackupPlanner"/> に委譲し、本クラスは実ファイル I/O・
/// ZIP 操作に専念する。上書き前に必ず .bak を作成する (論点3)。
/// </remarks>
public class BackupService
{
    private readonly string _confDirectory; // config.json / projects.json の場所 (ADR-0041)
    private readonly string _dataDirectory;  // projects.json / logs の場所
    private readonly JsonSerializerOptions _jsonOptions;

    /// <param name="confDirectory">config.json / projects.json のあるフォルダ (exe直下/conf)。</param>
    /// <param name="dataDirectory">logs のあるフォルダ (通常 ./data)。</param>
    public BackupService(string confDirectory, string dataDirectory)
    {
        _confDirectory = confDirectory;
        _dataDirectory = dataDirectory;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }

    /// <summary>実ファイルパスを種別・ZIP内パスから解決する。</summary>
    private string ResolveSourcePath(BackupItemKind kind) => kind switch
    {
        BackupItemKind.Config => Path.Combine(_confDirectory, "config.json"),
        BackupItemKind.Projects => Path.Combine(_confDirectory, "projects.json"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "解決不能な種別です。")
    };

    // ── Export ────────────────────────────────────

    /// <summary>
    /// 選択スコープに従って ZIP バックアップを作成する。
    /// </summary>
    /// <param name="scope">含める対象。</param>
    /// <param name="destinationZipPath">出力先 ZIP のフルパス。</param>
    /// <param name="appVersion">作成時のアプリバージョン (manifest 用)。</param>
    /// <returns>ZIP に含めた項目数 (manifest 除く)。</returns>
    public async Task<int> ExportAsync(
        BackupScope scope,
        string destinationZipPath,
        string appVersion,
        CancellationToken cancellationToken = default)
    {
        int count = 0;
        Directory.CreateDirectory(Path.GetDirectoryName(destinationZipPath)!);

        // 既存 ZIP があれば消してから作る (Create モードは上書き不可のため)
        if (File.Exists(destinationZipPath))
            File.Delete(destinationZipPath);

        using var zip = ZipFile.Open(destinationZipPath, ZipArchiveMode.Create);

        // manifest.json を先頭に
        var manifest = new BackupManifest(
            FormatVersion: BackupPlanner.CurrentFormatVersion,
            CreatedAt: DateTimeOffset.Now,
            AppVersion: appVersion,
            Scope: scope);
        await WriteManifestAsync(zip, manifest, cancellationToken);

        // 固定エントリ (config / projects)
        foreach (var entry in BackupPlanner.BuildEntries(scope))
        {
            var sourcePath = ResolveSourcePath(entry.Kind);
            if (File.Exists(sourcePath))
            {
                zip.CreateEntryFromFile(sourcePath, entry.ZipEntryPath, CompressionLevel.Optimal);
                count++;
            }
        }

        // 稼働記録 (可変個数。実走査は I/O 層の責務)
        if (scope.HasFlag(BackupScope.WorkLogs))
        {
            var logsDir = Path.Combine(_dataDirectory, "logs");
            if (Directory.Exists(logsDir))
            {
                foreach (var file in Directory.EnumerateFiles(logsDir, "*", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var relative = Path.GetRelativePath(_dataDirectory, file).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, $"data/{relative}", CompressionLevel.Optimal);
                    count++;
                }
            }
        }

        return count;
    }

    private async Task WriteManifestAsync(
        ZipArchive zip, BackupManifest manifest, CancellationToken ct)
    {
        var entry = zip.CreateEntry(BackupPlanner.ManifestEntryPath, CompressionLevel.Optimal);
        await using var stream = entry.Open();
        await JsonSerializer.SerializeAsync(stream, manifest, _jsonOptions, ct);
    }

    // ── Import (ZIP) ──────────────────────────────

    /// <summary>
    /// ZIP バックアップをインポートする。既存ファイルは .bak 退避後に上書きする。
    /// </summary>
    /// <returns>復元した項目数。</returns>
    /// <exception cref="InvalidOperationException">manifest 不在・非互換バージョンの場合。</exception>
    public async Task<int> ImportZipAsync(
        string zipPath,
        CancellationToken cancellationToken = default)
    {
        using var zip = ZipFile.OpenRead(zipPath);

        // manifest 検証
        var manifestEntry = zip.GetEntry(BackupPlanner.ManifestEntryPath)
            ?? throw new InvalidOperationException(
                "manifest.json が見つかりません。WorkLogger のバックアップ ZIP ではない可能性があります。");

        BackupManifest? manifest;
        await using (var ms = manifestEntry.Open())
        {
            manifest = await JsonSerializer.DeserializeAsync<BackupManifest>(
                ms, _jsonOptions, cancellationToken);
        }

        if (manifest is null)
            throw new InvalidOperationException("manifest.json の解析に失敗しました。");

        if (!BackupPlanner.IsCompatible(manifest.FormatVersion))
            throw new InvalidOperationException(
                $"このバックアップ形式 (v{manifest.FormatVersion}) は現在のアプリ" +
                $" (対応 v{BackupPlanner.CurrentFormatVersion}) では読み込めません。");

        int count = 0;
        var now = DateTimeOffset.Now;

        foreach (var entry in zip.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(entry.Name)) continue; // ディレクトリエントリ

            var kind = BackupPlanner.Classify(entry.FullName);
            var destPath = ResolveDestPath(kind, entry.FullName);
            if (destPath is null) continue; // Manifest / Unknown はスキップ

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            BackupExistingFile(destPath, now); // .bak 退避
            entry.ExtractToFile(destPath, overwrite: true);
            count++;
        }

        return count;
    }

    /// <summary>ZIP 内エントリの展開先実パスを解決する (Manifest/Unknown は null)。</summary>
    private string? ResolveDestPath(BackupItemKind kind, string zipEntryFullName) => kind switch
    {
        BackupItemKind.Config => Path.Combine(_confDirectory, "config.json"),
        BackupItemKind.Projects => Path.Combine(_confDirectory, "projects.json"),
        // logs は data/logs/... の相対を維持して復元
        BackupItemKind.WorkLog => Path.Combine(
            _dataDirectory,
            zipEntryFullName.Replace('\\', '/')["data/".Length..].Replace('/', Path.DirectorySeparatorChar)),
        _ => null
    };

    // ── Import (単体 JSON) ─────────────────────────

    /// <summary>
    /// 単体 JSON (config.json / projects.json) をインポートする。
    /// </summary>
    /// <returns>復元できたら true。非対応ファイルなら false。</returns>
    public Task<bool> ImportSingleJsonAsync(
        string jsonPath,
        CancellationToken cancellationToken = default)
    {
        var source = BackupPlanner.DetectSource(jsonPath);
        if (source.Kind != ImportSourceKind.SingleJson)
            return Task.FromResult(false);

        var destPath = source.ItemKind switch
        {
            BackupItemKind.Config => Path.Combine(_confDirectory, "config.json"),
            BackupItemKind.Projects => Path.Combine(_confDirectory, "projects.json"),
            _ => null
        };
        if (destPath is null) return Task.FromResult(false);

        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
        BackupExistingFile(destPath, DateTimeOffset.Now);
        File.Copy(jsonPath, destPath, overwrite: true);
        return Task.FromResult(true);
    }

    // ── 共通: .bak 退避 ───────────────────────────

    /// <summary>既存ファイルがあればタイムスタンプ付き .bak にコピー退避する。</summary>
    private static void BackupExistingFile(string filePath, DateTimeOffset timestamp)
    {
        if (!File.Exists(filePath)) return;

        var dir = Path.GetDirectoryName(filePath)!;
        var bakName = BackupPlanner.BuildBackupFileName(Path.GetFileName(filePath), timestamp);
        File.Copy(filePath, Path.Combine(dir, bakName), overwrite: true);
    }
}