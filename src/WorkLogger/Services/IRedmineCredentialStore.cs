using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// Redmine APIキーの保存/読み込みの抽象 (ADR-0040 / URL分離は ADR-0042)。
/// </summary>
public interface IRedmineCredentialStore
{
    bool Exists { get; }
    Task SaveAsync(RedmineCredential credential, CancellationToken cancellationToken = default);
    Task<RedmineCredential?> LoadAsync(CancellationToken cancellationToken = default);
    void Delete();

    /// <summary>
    /// 旧形式(URL+APIキー)の dat から URL を取り出し、dat を APIキーのみへ書き直す (ADR-0042)。
    /// 移行不要 (既にキーのみ / 未保存) の場合は null を返す。冪等。
    /// </summary>
    Task<string?> MigrateToKeyOnlyAsync(CancellationToken cancellationToken = default);
}