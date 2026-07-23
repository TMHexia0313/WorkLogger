namespace WorkLogger.Models;

/// <summary>
/// Redmine 接続情報 (Phase 6-B / ADR-0042 で APIキーのみに縮小)。
/// </summary>
/// <remarks>
/// URL は config.json (平文) へ移管 (ADR-0042)。API キーのみ DPAPI で
/// 暗号化して redmine.dat に保存する。
/// </remarks>
public record RedmineCredential(
    string ApiKey
);