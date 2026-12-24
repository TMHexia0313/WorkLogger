using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using WorkLogger.ViewModels;
using Xunit;

namespace WorkLogger.Tests.ViewModels;

public class RedmineSubmitViewModelTests
{
    private static readonly TimeSpan Jst = TimeSpan.FromHours(9);
    private static readonly DateOnly D = new(2026, 7, 17);
    private static readonly RedmineCredential Cred = new("key");

    // ── 最小 fake (Aggregator に食わせる) ──
    private sealed class FakeStorage : IStorageService
    {
        private readonly Dictionary<DateOnly, List<WorkEntry>> _byDate;
        public List<WorkEntry>? Overwritten { get; private set; }
        public DateOnly? OverwrittenDate { get; private set; }

        public FakeStorage(IEnumerable<WorkEntry> entries)
            => _byDate = entries.GroupBy(e => e.BusinessDate)
                                .ToDictionary(g => g.Key, g => g.ToList());

        public Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(DateOnly d, CancellationToken ct = default)
            => Task.FromResult((IReadOnlyList<WorkEntry>)(_byDate.TryGetValue(d, out var l) ? l : new()));
        public Task AppendAsync(WorkEntry e, CancellationToken ct = default) => throw new NotImplementedException();
        public Task OverwriteByBusinessDateAsync(DateOnly d, IReadOnlyList<WorkEntry> e, CancellationToken ct = default)
        {
            OverwrittenDate = d;
            Overwritten = e.ToList();
            _byDate[d] = Overwritten;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeProjectRepo : IProjectRepository
    {
        public Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(CancellationToken ct = default)
            => Task.FromResult((IReadOnlyList<ProjectMaster>)Array.Empty<ProjectMaster>());
        public Task SaveAsync(IReadOnlyList<ProjectMaster> p, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private static WorkEntry Work(string issue = "100", bool synced = false, double dur = 1.0)
    {
        var start = new DateTimeOffset(D.Year, D.Month, D.Day, 9, 0, 0, Jst);
        return new WorkEntry(Guid.NewGuid(), EntryType.Work, D, start, start.AddHours(dur),
            "作業", "proj-a", "開発", issue, synced, false, null);
    }

    private static RedmineSubmitViewModel Build(
        FakeStorage storage, FakeRedmineClient client, out FakeRedmineClientFactory factory)
    {
        var aggregator = new TimeEntryAggregator(storage, new FakeProjectRepo());
        factory = new FakeRedmineClientFactory(client);
        return new RedmineSubmitViewModel(
            new FakeCredentialStore(Cred), aggregator, storage, factory, defaultActivityId: 15, redmineUrl: "https://x/")
        {
            FromDate = D.ToDateTime(TimeOnly.MinValue),
            ToDate = D.ToDateTime(TimeOnly.MinValue)
        };
    }

    [Fact]
    public async Task Aggregate_未同期エントリがItemsに反映される()
    {
        var storage = new FakeStorage(new[] { Work("100"), Work("100") });
        var client = new FakeRedmineClient
        {
            Activities = new List<RedmineActivity> { new() { Id = 15, Name = "開発" } }
        };
        var vm = Build(storage, client, out _);

        await vm.AggregateCommand.ExecuteAsync(null);

        var item = Assert.Single(vm.Items);
        Assert.Equal(2.0, item.ToSubmission().Hours); // 合算
    }

    [Fact]
    public async Task Submit_未選択_エラーイベント()
    {
        var storage = new FakeStorage(Array.Empty<WorkEntry>());
        var vm = Build(storage, new FakeRedmineClient(), out _);
        string? err = null;
        vm.RequestShowError += (t, m) => err = t;

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal("未選択", err);
    }

    [Fact]
    public async Task Submit_成功_同期フラグが更新される()
    {
        var storage = new FakeStorage(new[] { Work("100") });
        var client = new FakeRedmineClient
        {
            Activities = new List<RedmineActivity> { new() { Id = 15, Name = "開発" } }
        };
        var vm = Build(storage, client, out _);
        vm.RequestConfirmSubmit += _ => true;         // 確認をtrueに
        vm.RequestShowInfo += (_, _) => { };
        vm.RequestClose += _ => { };

        await vm.AggregateCommand.ExecuteAsync(null);
        foreach (var i in vm.Items) i.IsSelected = true;
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Single(client.PostedSubmissions);       // 送信された
        Assert.NotNull(storage.Overwritten);           // 同期フラグ更新の書き戻し
        Assert.All(storage.Overwritten!, e => Assert.True(e.SyncedToRedmine));
    }

    [Fact]
    public async Task Submit_activity選択肢が空_未選択エラーになる()
    {
        var storage = new FakeStorage(new[] { Work("100") });
        // Activities を空にする → SubmitItemViewModel.SelectedActivity が null になる
        var client = new FakeRedmineClient { Activities = new List<RedmineActivity>() };
        var vm = Build(storage, client, out _);
        vm.RequestConfirmSubmit += _ => true;
        string? err = null;
        vm.RequestShowError += (t, m) => err = t;

        await vm.AggregateCommand.ExecuteAsync(null);
        foreach (var i in vm.Items) i.IsSelected = true;
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal("作業分類未選択", err);
    }

    [Fact]
    public async Task ToSubmission_選択したactivityIdが反映される()
    {
        var storage = new FakeStorage(new[] { Work("100") });
        var client = new FakeRedmineClient
        {
            Activities = new List<RedmineActivity>
            {
                new() { Id = 15, Name = "開発" },
                new() { Id = 99, Name = "レビュー" },
            }
        };
        var vm = Build(storage, client, out _);
        await vm.AggregateCommand.ExecuteAsync(null);

        var item = vm.Items.Single();
        item.SelectedActivity = new RedmineActivity { Id = 99, Name = "レビュー" };
        Assert.Equal(99, item.ToSubmission().ActivityId);
    }
}