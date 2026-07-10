namespace WorkLogger.Models;

/// <summary>
/// Redmine 接続情報 (Phase 6-B)。
/// </summary>
/// <remarks>
/// URL は平文、API キーは DPAPI で暗号化して保存 (ADR-0028)。
/// config.json とは別ファイル (redmine.dat) で管理。
/// </remarks>
public record RedmineCredential(
    string BaseUrl,
    string ApiKey
);