using System.IO;
using WorkLogger.Models.Backup;

namespace WorkLogger.Services;

/// <summary>
/// バックアップ/インポートの判断ロジックを担う純粋関数群 (v1.3.0, ADR-0024)。
/// </summary>
/// <remarks>
/// ファイル I/O・ZIP 操作に依存せず、単体テスト可能な判断のみを提供する。
/// 実 I/O は <see cref="BackupService"/> が担う。
/// </remarks>
public static class BackupPlanner
{
    /// <summary>現在サポートするバックアップ形式バージョン。</summary>
    public const int CurrentFormatVersion = 1;

    /// <summary>ZIP 内の固定パス。</summary>
    public const string ManifestEntryPath = "manifest.json";
    public const string ConfigEntryPath = "config.json";
    public const string ProjectsEntryPath = "data/projects.json";
    public const string WorkLogsPrefix = "data/logs/";

    /// <summary>
    /// 選択スコープから、ZIP に含めるべき固定エントリの一覧を構築する。
    /// </summary>
    /// <remarks>
    /// WorkLogs は可変個数 (実ファイル依存) のため、ここには含めない。
    /// 固定単一ファイル (config/projects) のみを対象とする。
    /// </remarks>
    public static IReadOnlyList<BackupEntry> BuildEntries(BackupScope scope)
    {
        var entries = new List<BackupEntry>();

        if (scope.HasFlag(BackupScope.Config))
            entries.Add(new BackupEntry(BackupItemKind.Config, ConfigEntryPath));

        if (scope.HasFlag(BackupScope.Projects))
            entries.Add(new BackupEntry(BackupItemKind.Projects, ProjectsEntryPath));

        return entries;
    }

    /// <summary>
    /// ZIP 内エントリパスから項目種別を分類する。
    /// </summary>
    public static BackupItemKind Classify(string entryPath)
    {
        if (string.IsNullOrWhiteSpace(entryPath))
            return BackupItemKind.Unknown;

        // 区切りを正規化して比較 (ZIP は '/' 区切り)
        var normalized = entryPath.Replace('\\', '/').TrimStart('/');

        if (normalized.Equals(ManifestEntryPath, StringComparison.OrdinalIgnoreCase))
            return BackupItemKind.Manifest;

        if (normalized.Equals(ConfigEntryPath, StringComparison.OrdinalIgnoreCase))
            return BackupItemKind.Config;

        if (normalized.Equals(ProjectsEntryPath, StringComparison.OrdinalIgnoreCase))
            return BackupItemKind.Projects;

        if (normalized.StartsWith(WorkLogsPrefix, StringComparison.OrdinalIgnoreCase)
            && !normalized.EndsWith('/'))
            return BackupItemKind.WorkLog;

        return BackupItemKind.Unknown;
    }

    /// <summary>
    /// インポートしようとするバックアップ形式が現在のアプリで読めるか判定する。
    /// </summary>
    /// <remarks>
    /// 同一メジャー内は後方互換とし、"現在サポート以下" のバージョンを受理する。
    /// 未来のバージョン (current より大きい) は読めないものとして拒否する。
    /// </remarks>
    public static bool IsCompatible(int manifestVersion, int currentVersion = CurrentFormatVersion)
        => manifestVersion >= 1 && manifestVersion <= currentVersion;

    /// <summary>
    /// インポート元ファイル名から、受理可否と種別を判定する。
    /// </summary>
    /// <remarks>
    /// - .zip → ZIP バックアップ (manifest 前提)。
    /// - config.json / projects.json → 単体 JSON インポート (ファイル名で判定, 論点2)。
    /// - それ以外 → 非対応。
    /// </remarks>
    public static ImportSource DetectSource(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return new ImportSource(ImportSourceKind.Unsupported, BackupItemKind.Unknown);

        var name = Path.GetFileName(fileName);
        var ext = Path.GetExtension(name);

        if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return new ImportSource(ImportSourceKind.Zip, BackupItemKind.Unknown);

        if (name.Equals("config.json", StringComparison.OrdinalIgnoreCase))
            return new ImportSource(ImportSourceKind.SingleJson, BackupItemKind.Config);

        if (name.Equals("projects.json", StringComparison.OrdinalIgnoreCase))
            return new ImportSource(ImportSourceKind.SingleJson, BackupItemKind.Projects);

        return new ImportSource(ImportSourceKind.Unsupported, BackupItemKind.Unknown);
    }

    /// <summary>
    /// 上書き前バックアップ (.bak) のファイル名を生成する。
    /// </summary>
    /// <param name="originalFileName">元のファイル名 (例: "config.json")。</param>
    /// <param name="timestamp">タイムスタンプ。</param>
    /// <returns>例: "config.json.20260717_103045.bak"</returns>
    public static string BuildBackupFileName(string originalFileName, DateTimeOffset timestamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        return $"{originalFileName}.{timestamp:yyyyMMdd_HHmmss}.bak";
    }
}

/// <summary>インポート元の形態。</summary>
public enum ImportSourceKind
{
    Unsupported = 0,
    Zip,
    SingleJson,
}

/// <summary>
/// インポート元の判定結果。
/// </summary>
/// <param name="Kind">形態 (ZIP / 単体JSON / 非対応)。</param>
/// <param name="ItemKind">単体JSON の場合の種別 (config/projects)。ZIP 時は Unknown。</param>
public record ImportSource(ImportSourceKind Kind, BackupItemKind ItemKind);