using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// Redmine 接続情報の保存/読み込みの抽象 (ADR-0040 / v1.3.1)。
/// </summary>
public interface IRedmineCredentialStore
{
    bool Exists { get; }
    Task SaveAsync(RedmineCredential credential, CancellationToken cancellationToken = default);
    Task<RedmineCredential?> LoadAsync(CancellationToken cancellationToken = default);
    void Delete();
}