using WorkLogger.Models;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class RecoveryServiceTests
{
    private static readonly TimeSpan JST = TimeSpan.FromHours(9);
    private static readonly DateOnly D = new(2026, 7, 17);

    // fake: 追記を記録
    private sealed class FakeStorage : IStorageService
    {
        public List<WorkEntry> Appended { get; } = new();
        public Task AppendAsync(WorkEntry e, CancellationToken ct = default)
        { Appended.Add(e); return Task.CompletedTask; }
        public Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(DateOnly d, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WorkEntry>>(Array.Empty<WorkEntry>());
        public Task OverwriteByBusinessDateAsync(DateOnly d, IReadOnlyList<WorkEntry> e, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    // fake: current.json 操作を記録
    private sealed class FakeCurrentEntryStorage : ICurrentEntryStorage
    {
        public int ClearCount { get; private set; }
        public CurrentEntryState? Saved { get; private set; }
        public Task SaveAsync(CurrentEntryState s, CancellationToken ct = default)
        { Saved = s; return Task.CompletedTask; }
        public Task<CurrentEntryState?> LoadAsync(CancellationToken ct = default)
            => Task.FromResult(Saved);
        public Task ClearAsync(CancellationToken ct = default)
        { ClearCount++; return Task.CompletedTask; }
    }

    private static WorkEntry Business(DateOnly date, int startHour = 9)
    {
        var start = new DateTimeOffset(date.Year, date.Month, date.Day, startHour, 0, 0, JST);
        return new WorkEntry(Guid.NewGuid(), EntryType.BusinessStart, date,
            start, null, null, null, null, null, false, false, null);
    }
    private static WorkEntry Work(DateOnly date, int startHour = 10)
    {
        var start = new DateTimeOffset(date.Year, date.Month, date.Day, startHour, 0, 0, JST);
        return new WorkEntry(Guid.NewGuid(), EntryType.Work, date,
            start, null, "作業", "p", "c", null, false, false, null);
    }

    private static (RecoveryService sut, FakeStorage storage, FakeCurrentEntryStorage cur, TimeTracker tracker)
        Create(DateTimeOffset now)
    {
        var storage = new FakeStorage();
        var cur = new FakeCurrentEntryStorage();
        var tracker = new TimeTracker(storage, cur, () => now);
        var sut = new RecoveryService(storage, cur, tracker, () => now);
        return (sut, storage, cur, tracker);
    }

    private static readonly DateTimeOffset Now =
        new(2026, 7, 17, 12, 0, 0, JST);

    // ══ ExecuteAsync ══

    [Fact]
    public async Task Execute_EndAtSavedTime_保存時刻で確定追記しクリア()
    {
        var (sut, storage, cur, _) = Create(Now);
        var savedAt = new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST);
        var state = new CurrentEntryState(Business(D), Work(D), savedAt);

        await sut.ExecuteAsync(state, RecoveryChoice.EndAtSavedTime, TestContext.Current.CancellationToken);

        Assert.Equal(2, storage.Appended.Count); // Work + Business
        Assert.All(storage.Appended, e => Assert.Equal(savedAt, e.EndTime));
        Assert.Equal(1, cur.ClearCount);
    }

    [Fact]
    public async Task Execute_EndAtNow_現在時刻で確定追記しクリア()
    {
        var (sut, storage, cur, _) = Create(Now);
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.ExecuteAsync(state, RecoveryChoice.EndAtNow, TestContext.Current.CancellationToken);

        Assert.Equal(2, storage.Appended.Count);
        Assert.All(storage.Appended, e => Assert.Equal(Now, e.EndTime));
        Assert.Equal(1, cur.ClearCount);
    }

    [Fact]
    public async Task Execute_Restore_状態復元しcurrentは残す()
    {
        var (sut, storage, cur, tracker) = Create(Now);
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.ExecuteAsync(state, RecoveryChoice.Restore, TestContext.Current.CancellationToken);

        Assert.Equal(TrackerState.Recording, tracker.State); // 業務+作業で復元
        Assert.Empty(storage.Appended);  // 追記しない
        Assert.Equal(0, cur.ClearCount); // クリアしない (残す)
    }

    [Fact]
    public async Task Execute_Discard_クリアのみで追記なし()
    {
        var (sut, storage, cur, _) = Create(Now);
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.ExecuteAsync(state, RecoveryChoice.Discard, TestContext.Current.CancellationToken);

        Assert.Empty(storage.Appended);
        Assert.Equal(1, cur.ClearCount);
    }

    [Fact]
    public async Task Execute_作業なしならBusinessのみ追記される()
    {
        var (sut, storage, cur, _) = Create(Now);
        var savedAt = new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST);
        var state = new CurrentEntryState(Business(D), null, savedAt); // Ready状態

        await sut.ExecuteAsync(state, RecoveryChoice.EndAtSavedTime, TestContext.Current.CancellationToken);

        var e = Assert.Single(storage.Appended);
        Assert.Equal(EntryType.BusinessStart, e.Type);
    }

    // ══ HandleBusinessDayCrossoverAsync ══

    [Fact]
    public async Task Crossover_EndYesterdayAt2359_前日2359で確定しForceReset()
    {
        var (sut, storage, cur, tracker) = Create(Now);
        // TimeTracker を Recording 状態にしておく (ForceReset の効果確認用)
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.HandleBusinessDayCrossoverAsync(state,
            BusinessDayChoice.EndYesterdayAt2359, TestContext.Current.CancellationToken);

        Assert.Equal(2, storage.Appended.Count);
        var expected = new DateTimeOffset(D.ToDateTime(new TimeOnly(23, 59)), JST);
        Assert.All(storage.Appended, e => Assert.Equal(expected, e.EndTime));
        Assert.Equal(TrackerState.Idle, tracker.State); // ForceReset
        Assert.Equal(1, cur.ClearCount);
    }

    [Fact]
    public async Task Crossover_EndYesterdayAt2200_前日2200で確定()
    {
        var (sut, storage, cur, _) = Create(Now);
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.HandleBusinessDayCrossoverAsync(state,
            BusinessDayChoice.EndYesterdayAt2200, TestContext.Current.CancellationToken);

        var expected = new DateTimeOffset(D.ToDateTime(new TimeOnly(22, 0)), JST);
        Assert.All(storage.Appended, e => Assert.Equal(expected, e.EndTime));
        Assert.Equal(1, cur.ClearCount);
    }

    [Fact]
    public async Task Crossover_ContinueAsYesterday_何もしない()
    {
        var (sut, storage, cur, _) = Create(Now);
        var state = new CurrentEntryState(Business(D), Work(D),
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        await sut.HandleBusinessDayCrossoverAsync(state,
            BusinessDayChoice.ContinueAsYesterday, TestContext.Current.CancellationToken);

        Assert.Empty(storage.Appended);  // 追記なし
        Assert.Equal(0, cur.ClearCount); // クリアなし
    }

    // ══ IsBusinessDayCrossover ══

    [Fact]
    public void Crossover判定_BusinessEntryがnullならfalse()
    {
        var (sut, _, _, _) = Create(Now);
        var state = new CurrentEntryState(null, null,
            new DateTimeOffset(2026, 7, 17, 18, 0, 0, JST));

        Assert.False(sut.IsBusinessDayCrossover(state, cutoffHour: 5));
    }

    [Fact]
    public void Crossover判定_業務日が変わっていればtrue()
    {
        // now = 7/18 12:00 (cutoff5以上→業務日7/18)、前回業務日=7/17 → 跨ぎ
        var now = new DateTimeOffset(2026, 7, 18, 12, 0, 0, JST);
        var (sut, _, _, _) = Create(now);
        var state = new CurrentEntryState(Business(D), null, // D = 7/17
            new DateTimeOffset(2026, 7, 17, 23, 0, 0, JST));

        Assert.True(sut.IsBusinessDayCrossover(state, cutoffHour: 5));
    }

    [Fact]
    public void Crossover判定_同一業務日ならfalse()
    {
        // now = 7/18 03:00 (cutoff5未満→前日扱い=7/17)、前回業務日=7/17 → 同一
        var now = new DateTimeOffset(2026, 7, 18, 3, 0, 0, JST);
        var (sut, _, _, _) = Create(now);
        var state = new CurrentEntryState(Business(D), null, // D = 7/17
            new DateTimeOffset(2026, 7, 17, 23, 0, 0, JST));

        Assert.False(sut.IsBusinessDayCrossover(state, cutoffHour: 5));
    }
}