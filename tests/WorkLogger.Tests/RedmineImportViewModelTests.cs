using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using WorkLogger.ViewModels;
using Xunit;

namespace WorkLogger.Tests.ViewModels;

public class RedmineImportViewModelTests
{
    private sealed class FakeProjectRepo : IProjectRepository
    {
        public List<ProjectMaster> Saved { get; private set; } = new();
        private readonly List<ProjectMaster> _existing;
        public FakeProjectRepo(params ProjectMaster[] existing) => _existing = existing.ToList();

        public Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(CancellationToken ct = default)
            => Task.FromResult((IReadOnlyList<ProjectMaster>)_existing);
        public Task SaveAsync(IReadOnlyList<ProjectMaster> projects, CancellationToken ct = default)
        { Saved = projects.ToList(); return Task.CompletedTask; }
    }

    private static readonly RedmineCredential Cred = new("key");

    [Fact]
    public async Task Fetch_成功_AllProjectsに反映される()
    {
        var client = new FakeRedmineClient
        {
            Projects = new List<RedmineProject>
            {
                new() { Id = 1, Name = "案件A", Identifier = "proj-a" },
                new() { Id = 2, Name = "案件B", Identifier = "proj-b" },
            }
        };
        var vm = new RedmineImportViewModel(
            new FakeCredentialStore(Cred),
            new FakeProjectRepo(),
            new FakeRedmineClientFactory(client),
            "https://x/");

        await vm.FetchCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.AllProjects.Count);
        Assert.True(client.Disposed); // using で破棄されたか
    }

    [Fact]
    public async Task Fetch_未設定_エラーイベントが発火しクライアントは生成されない()
    {
        var factory = new FakeRedmineClientFactory();
        string? errorTitle = null;
        var vm = new RedmineImportViewModel(
            new FakeCredentialStore(cred: null),  // 未設定
            new FakeProjectRepo(),
            factory,
            "https://x/");
        vm.RequestShowError += (t, m) => errorTitle = t;

        await vm.FetchCommand.ExecuteAsync(null);

        Assert.Equal("未設定", errorTitle);
        Assert.Equal(0, factory.CreateCallCount); // クライアント生成されない
    }

    [Fact]
    public async Task Import_未選択_エラーイベントが発火する()
    {
        var vm = new RedmineImportViewModel(
            new FakeCredentialStore(Cred),
            new FakeProjectRepo(),
            new FakeRedmineClientFactory(),
            "https://x/");
        string? errorTitle = null;
        vm.RequestShowError += (t, m) => errorTitle = t;

        await vm.ImportCommand.ExecuteAsync(null);

        Assert.Equal("未選択", errorTitle);
    }
}