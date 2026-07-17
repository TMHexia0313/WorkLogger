using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// Redmine 接続情報を DPAPI で暗号化して保存/読み込みするサービス (Phase 6-B)。
/// </summary>
/// <remarks>
/// <para>
/// Windows DPAPI (ProtectedData) で API キーを暗号化。
/// CurrentUser スコープ = ログインユーザーのみ復号可能 (他ユーザー/他 PC は不可)。
/// </para>
/// <para>
/// 保存先: redmine.dat (config.json と分離、.gitignore + 配布除外)。
/// URL も含めて JSON にして丸ごと暗号化。
/// </para>
/// </remarks>
public class RedmineCredentialStore : IRedmineCredentialStore
{
    private readonly string _filePath;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("WorkLogger.Redmine.v1");

    /// <summary>
    /// <see cref="RedmineCredentialStore"/> を初期化する。
    /// </summary>
    /// <param name="directory">保存先ディレクトリ。省略時はカレント (exe と同じ)。</param>
    public RedmineCredentialStore(string? directory = null)
    {
        var baseDir = directory ?? Directory.GetCurrentDirectory();
        _filePath = Path.Combine(baseDir, "redmine.dat");
    }

    /// <summary>接続情報が保存されているか。</summary>
    public bool Exists => File.Exists(_filePath);

    /// <summary>
    /// Redmine 接続情報を暗号化して保存する。
    /// </summary>
    public async Task SaveAsync(RedmineCredential credential, CancellationToken cancellationToken = default)
    {
        // JSON にシリアライズ
        var json = JsonSerializer.Serialize(credential);
        var plainBytes = Encoding.UTF8.GetBytes(json);

        // DPAPI で暗号化 (CurrentUser スコープ)
        var encrypted = ProtectedData.Protect(
            plainBytes,
            Entropy,
            DataProtectionScope.CurrentUser);

        await File.WriteAllBytesAsync(_filePath, encrypted, cancellationToken);
    }

    /// <summary>
    /// Redmine 接続情報を復号して読み込む。
    /// </summary>
    /// <returns>接続情報。ファイルがない場合は null。</returns>
    public async Task<RedmineCredential?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            var encrypted = await File.ReadAllBytesAsync(_filePath, cancellationToken);

            // DPAPI で復号
            var plainBytes = ProtectedData.Unprotect(
                encrypted,
                Entropy,
                DataProtectionScope.CurrentUser);

            var json = Encoding.UTF8.GetString(plainBytes);
            return JsonSerializer.Deserialize<RedmineCredential>(json);
        }
        catch (CryptographicException)
        {
            // 復号失敗 (別ユーザー/別 PC で作成された等)
            return null;
        }
    }

    /// <summary>
    /// 保存された接続情報を削除する。
    /// </summary>
    public void Delete()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }
}