using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;

namespace WorkLogger.Tests.Fakes;

/// <summary>仕込んだ値を返すだけの IRedmineClient fake。</summary>
public sealed class FakeRedmineClient : IRedmineClient
{
    // 呼び出し記録・戻り値の仕込み
    public (bool Success, string Message) TestConnectionResult { get; set; } = (true, "OK");
    public IReadOnlyList<RedmineProject> Projects { get; set; } = new List<RedmineProject>();
    public IReadOnlyList<RedmineActivity> Activities { get; set; } = new List<RedmineActivity>();
    public IReadOnlyList<TicketNode> TicketNodes { get; set; } = new List<TicketNode>();
    public IReadOnlyList<RedmineLeafIssue> LeafIssues { get; set; } = new List<RedmineLeafIssue>();

    /// <summary>PostTimeEntryAsync の戻り値を submission ごとに決める関数。既定は成功。</summary>
    public Func<TimeEntrySubmission, (bool Success, string Message)> PostBehavior { get; set; }
        = _ => (true, "送信成功");

    // 呼び出し検証用
    public List<TimeEntrySubmission> PostedSubmissions { get; } = new();
    public bool Disposed { get; private set; }

    public Task<(bool Success, string Message)> TestConnectionAsync(CancellationToken ct = default)
        => Task.FromResult(TestConnectionResult);

    public Task<IReadOnlyList<RedmineProject>> GetAllProjectsAsync(CancellationToken ct = default)
        => Task.FromResult(Projects);

    public Task<IReadOnlyList<RedmineActivity>> GetTimeEntryActivitiesAsync(CancellationToken ct = default)
        => Task.FromResult(Activities);

    public Task<(bool Success, string Message)> PostTimeEntryAsync(
        TimeEntrySubmission submission, CancellationToken ct = default)
    {
        PostedSubmissions.Add(submission);
        return Task.FromResult(PostBehavior(submission));
    }

    public Task<IReadOnlyList<RedmineLeafIssue>> GetLeafIssuesAsync(
        string projectId, IProgress<int>? progress = null, CancellationToken ct = default)
        => Task.FromResult(LeafIssues);

    public Task<IReadOnlyList<TicketNode>> GetTicketNodesAsync(
        string projectId, IProgress<int>? progress = null, CancellationToken ct = default)
        => Task.FromResult(TicketNodes);

    public void Dispose() => Disposed = true;
}

/// <summary>常に同じ FakeRedmineClient を返すファクトリ。</summary>
public sealed class FakeRedmineClientFactory : IRedmineClientFactory
{
    public FakeRedmineClient Client { get; }
    public int CreateCallCount { get; private set; }
    public string? LastBaseUrl { get; private set; }
    public string? LastApiKey { get; private set; }

    public FakeRedmineClientFactory(FakeRedmineClient? client = null)
        => Client = client ?? new FakeRedmineClient();

    public IRedmineClient Create(string baseUrl, string apiKey)
    {
        CreateCallCount++;
        LastBaseUrl = baseUrl;
        LastApiKey = apiKey;
        return Client;
    }
}

/// <summary>メモリ上の cred を返すだけの IRedmineCredentialStore fake。</summary>
public sealed class FakeCredentialStore : IRedmineCredentialStore
{
    private RedmineCredential? _cred;

    public FakeCredentialStore(RedmineCredential? cred = null) => _cred = cred;

    public bool Exists => _cred is not null;
    public RedmineCredential? Saved { get; private set; }
    public bool Deleted { get; private set; }

    public Task SaveAsync(RedmineCredential credential, CancellationToken ct = default)
    {
        Saved = credential;
        _cred = credential;
        return Task.CompletedTask;
    }

    public Task<RedmineCredential?> LoadAsync(CancellationToken ct = default)
        => Task.FromResult(_cred);

    public void Delete() { Deleted = true; _cred = null; }

    // ADR-0042: 移行メソッド。テストでは「保持している旧URLを返してキーのみ化」を再現。
    public string? MigrateStubUrl { get; set; }        // テストから仕込む旧URL (null=移行不要)

    public Task<string?> MigrateToKeyOnlyAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(MigrateStubUrl))
            return Task.FromResult<string?>(null);      // 移行不要 (既にキーのみ/未保存)

        var url = MigrateStubUrl;
        MigrateStubUrl = null;                          // 冪等性: 2回目は null
        return Task.FromResult<string?>(url);
    }
}