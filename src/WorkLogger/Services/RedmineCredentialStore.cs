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

    /// <summary>
    /// 旧形式(URL+APIキー)の dat から URL を取り出し、dat を APIキーのみへ書き直す (ADR-0042)。
    /// 既にキーのみ / 未保存なら null。冪等。
    /// </summary>
    public async Task<string?> MigrateToKeyOnlyAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath)) return null;   // 未保存 = 移行不要
        try
        {
            var encrypted = await File.ReadAllBytesAsync(_filePath, cancellationToken);
            var plainBytes = ProtectedData.Unprotect(
                encrypted, Entropy, DataProtectionScope.CurrentUser);

            // 旧 record は URL+キーを丸ごと JSON 化しているため、新 record で
            // デシリアライズすると URL が失われる。生 JSON から直接読む。
            using var doc = JsonDocument.Parse(plainBytes);
            var root = doc.RootElement;

            // 旧形式のみ BaseUrl を持つ。無ければ既にキーのみ = 移行不要。
            if (!root.TryGetProperty("BaseUrl", out var urlProp)) return null;
            var url = urlProp.GetString();
            if (string.IsNullOrWhiteSpace(url)) return null;

            var apiKey = root.TryGetProperty("ApiKey", out var keyProp)
                ? keyProp.GetString() ?? ""
                : "";

            // dat を APIキーのみで書き直す (新 record)
            await SaveAsync(new RedmineCredential(apiKey), cancellationToken);
            return url;
        }
        catch (CryptographicException) { return null; }  // 別ユーザー/別PC 等
        catch (JsonException) { return null; }            // 想定外フォーマット
    }
}