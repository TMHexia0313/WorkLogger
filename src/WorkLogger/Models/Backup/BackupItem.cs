namespace WorkLogger.Models.Backup;

/// <summary>バックアップ内の 1 項目の種別。</summary>
public enum BackupItemKind
{
    Unknown = 0,
    Config,
    Projects,
    WorkLog,
    Manifest,
}

/// <summary>
/// ZIP 内に格納する 1 エントリの論理定義 (どの実ファイルを ZIP 内どのパスに置くか)。
/// </summary>
/// <param name="Kind">項目種別。</param>
/// <param name="ZipEntryPath">ZIP 内の相対パス (例: "config.json", "data/projects.json")。</param>
public record BackupEntry(BackupItemKind Kind, string ZipEntryPath);

/// <summary>
/// バックアップ ZIP のメタ情報 (manifest.json にシリアライズされる)。
/// </summary>
/// <param name="FormatVersion">バックアップ形式のバージョン。互換判定に使う。</param>
/// <param name="CreatedAt">作成日時 (JST 付き)。</param>
/// <param name="AppVersion">作成時のアプリバージョン。</param>
/// <param name="Scope">含まれる対象。</param>
public record BackupManifest(
    int FormatVersion,
    DateTimeOffset CreatedAt,
    string AppVersion,
    BackupScope Scope
);