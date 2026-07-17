namespace WorkLogger.Services;

/// <summary>
/// IRedmineClient を認証情報付きで都度生成するファクトリ (ADR-0040 / v1.3.1)。
/// </summary>
/// <remarks>
/// using による都度生成・破棄のライフサイクルと、呼び出しごとに異なる
/// 認証情報を保持する必要があるため、単一 IRedmineClient 注入ではなく
/// ファクトリ方式を採る。
/// </remarks>
public interface IRedmineClientFactory
{
    IRedmineClient Create(string baseUrl, string apiKey);
}

/// <summary>本番実装。RedmineClient を new して返すだけの薄い層。</summary>
public sealed class RedmineClientFactory : IRedmineClientFactory
{
    public IRedmineClient Create(string baseUrl, string apiKey)
        => new RedmineClient(baseUrl, apiKey);
}