namespace WorkLogger.Models.Backup;

/// <summary>
/// バックアップに含める対象を表すフラグ (v1.3.0, ADR-0024)。
/// </summary>
[Flags]
public enum BackupScope
{
    None = 0,

    /// <summary>アプリ設定 (config.json)。</summary>
    Config = 1 << 0,

    /// <summary>プロジェクトマスタ (projects.json)。</summary>
    Projects = 1 << 1,

    /// <summary>稼働記録 (data/logs 配下の JSONL)。ファイル数が多くなり得る。</summary>
    WorkLogs = 1 << 2,

    /// <summary>設定のみ (config + projects)。既定の軽量セット。</summary>
    Settings = Config | Projects,

    /// <summary>全部 (設定 + 稼働記録)。PC 移行向け。</summary>
    All = Config | Projects | WorkLogs,
}