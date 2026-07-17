using WorkLogger.Models;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class TimeTrackerTests
{
    // ── fake: IStorageService (追記されたエントリを記録するだけ) ──
    private sealed class FakeStorage : IStorageService
    {
        public List<WorkEntry> Appended { get; } = new();

        public Task AppendAsync(WorkEntry entry, CancellationToken ct = default)
        {
            Appended.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
            DateOnly businessDate, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WorkEntry>>(Array.Empty<WorkEntry>());

        public Task OverwriteByBusinessDateAsync(
            DateOnly businessDate, IReadOnlyList<WorkEntry> entries, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    // ── fake: ICurrentEntryStorage (save/clear の呼び出しを記録) ──
    private sealed class FakeCurrentEntryStorage : ICurrentEntryStorage
    {
        public CurrentEntryState? Saved { get; private set; }
        public int SaveCount { get; private set; }
        public int ClearCount { get; private set; }

        public Task SaveAsync(CurrentEntryState state, CancellationToken ct = default)
        {
            Saved = state;
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<CurrentEntryState?> LoadAsync(CancellationToken ct = default)
            => Task.FromResult(Saved);

        public Task ClearAsync(CancellationToken ct = default)
        {
            ClearCount++;
            return Task.CompletedTask;
        }
    }

    // ── 固定クロック ──
    private static readonly DateTimeOffset FixedNow =
        new(2026, 7, 17, 9, 0, 0, TimeSpan.FromHours(9));

    private static TimeTracker CreateTracker(
        out FakeStorage storage, out FakeCurrentEntryStorage current,
        DateTimeOffset? now = null)
    {
        storage = new FakeStorage();
        current = new FakeCurrentEntryStorage();
        var clock = now ?? FixedNow;
        return new TimeTracker(storage, current, () => clock);
    }

    // ── テスト1本目: Idle → Ready ──
    [Fact]
    public async Task StartBusiness_Idleから業務開始でReadyになる()
    {
        var tracker = CreateTracker(out var storage, out var current);

        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);

        // 状態が Ready へ
        Assert.Equal(TrackerState.Ready, tracker.State);
        // BusinessStart エントリが保持される (EndTime は null = 進行中)
        Assert.NotNull(tracker.CurrentBusinessEntry);
        Assert.Equal(EntryType.BusinessStart, tracker.CurrentBusinessEntry!.Type);
        Assert.Null(tracker.CurrentBusinessEntry.EndTime);
        // 業務日が固定時刻の日付で確定
        Assert.Equal(new DateOnly(2026, 7, 17), tracker.CurrentBusinessEntry.BusinessDate);
        // 作業エントリはまだ無い
        Assert.Null(tracker.CurrentWorkEntry);
        // current.json への保存が呼ばれた (JSONL 追記はまだ = 業務終了時)
        Assert.Equal(1, current.SaveCount);
        Assert.Empty(storage.Appended);
    }

    // ══ 正常遷移 ══

    [Fact]
    public async Task StartTask_Readyから作業開始でRecordingになる()
    {
        var tracker = CreateTracker(out var storage, out var current);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);

        await tracker.StartTaskAsync(
            "設計レビュー", "proj-1", "設計",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(TrackerState.Recording, tracker.State);
        Assert.NotNull(tracker.CurrentWorkEntry);
        Assert.Equal(EntryType.Work, tracker.CurrentWorkEntry!.Type);
        Assert.Equal("設計レビュー", tracker.CurrentWorkEntry.Description);
        Assert.Equal("proj-1", tracker.CurrentWorkEntry.ProjectId);
        Assert.Null(tracker.CurrentWorkEntry.EndTime);
        Assert.Empty(storage.Appended); // 作業開始ではまだ追記しない
    }

    [Fact]
    public async Task EndTask_RecordingからReadyに戻りJSONL追記される()
    {
        var start = new DateTimeOffset(2026, 7, 17, 9, 0, 0, TimeSpan.FromHours(9));
        var end = new DateTimeOffset(2026, 7, 17, 10, 30, 0, TimeSpan.FromHours(9));
        var clock = start;
        var storage = new FakeStorage();
        var current = new FakeCurrentEntryStorage();
        var tracker = new TimeTracker(storage, current, () => clock);

        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        await tracker.StartTaskAsync("実装", "proj-1", "開発",
            cancellationToken: TestContext.Current.CancellationToken);
        clock = end; // 作業終了時刻へ進める
        await tracker.EndTaskAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TrackerState.Ready, tracker.State);
        Assert.Null(tracker.CurrentWorkEntry);
        // JSONL に確定した Work エントリが1件追記される
        var appended = Assert.Single(storage.Appended);
        Assert.Equal(EntryType.Work, appended.Type);
        Assert.Equal(end, appended.EndTime);
    }

    [Fact]
    public async Task EndBusiness_ReadyからIdleに戻りcurrentがクリアされる()
    {
        var tracker = CreateTracker(out var storage, out var current);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);

        await tracker.EndBusinessAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TrackerState.Idle, tracker.State);
        Assert.Null(tracker.CurrentBusinessEntry);
        // BusinessStart が確定追記される
        var appended = Assert.Single(storage.Appended);
        Assert.Equal(EntryType.BusinessStart, appended.Type);
        Assert.NotNull(appended.EndTime);
        Assert.Equal(1, current.ClearCount); // current.json クリア
    }

    [Fact]
    public async Task EndBusiness_RecordingからはEndTask連鎖後にIdleになる()
    {
        var tracker = CreateTracker(out var storage, out var current);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        await tracker.StartTaskAsync("実装", "proj-1", "開発",
            cancellationToken: TestContext.Current.CancellationToken);

        await tracker.EndBusinessAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TrackerState.Idle, tracker.State);
        Assert.Null(tracker.CurrentBusinessEntry);
        Assert.Null(tracker.CurrentWorkEntry);
        // Work と BusinessStart の両方が追記される (ADR-0021 連鎖)
        Assert.Equal(2, storage.Appended.Count);
        Assert.Contains(storage.Appended, e => e.Type == EntryType.Work);
        Assert.Contains(storage.Appended, e => e.Type == EntryType.BusinessStart);
        Assert.Equal(1, current.ClearCount);
    }

    // ══ 業務日継承 ══

    [Fact]
    public async Task StartTask_作業は業務エントリのBusinessDateを継承する()
    {
        // 業務開始が 2026-07-17 02:00 (cutoff前でも業務日は当日として確定される点は別テスト)
        var businessStart = new DateTimeOffset(2026, 7, 17, 23, 0, 0, TimeSpan.FromHours(9));
        var taskStart = new DateTimeOffset(2026, 7, 18, 0, 30, 0, TimeSpan.FromHours(9)); // 日跨ぎ
        var clock = businessStart;
        var storage = new FakeStorage();
        var current = new FakeCurrentEntryStorage();
        var tracker = new TimeTracker(storage, current, () => clock);

        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        var businessDate = tracker.CurrentBusinessEntry!.BusinessDate;
        clock = taskStart; // 暦日は翌日へ
        await tracker.StartTaskAsync("深夜作業", "proj-1", "開発",
            cancellationToken: TestContext.Current.CancellationToken);

        // 作業の業務日は「暦日(7/18)」ではなく業務エントリの業務日(7/17)を継承
        Assert.Equal(businessDate, tracker.CurrentWorkEntry!.BusinessDate);
        Assert.Equal(new DateOnly(2026, 7, 17), tracker.CurrentWorkEntry.BusinessDate);
    }

    // ══ 異常遷移 (防御的例外) ══

    [Fact]
    public async Task StartTask_IdleからはInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tracker.StartTaskAsync("x", "p", "c",
                cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EndTask_IdleからはInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tracker.EndTaskAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EndBusiness_IdleからはInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tracker.EndBusinessAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartBusiness_ReadyからはInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tracker.StartBusinessAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartTask_Recordingからの二重開始はInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        await tracker.StartTaskAsync("1つ目", "p", "c",
            cancellationToken: TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tracker.StartTaskAsync("2つ目", "p", "c",
                cancellationToken: TestContext.Current.CancellationToken));
    }

    // ══ 特殊操作: RestoreState ══

    [Fact]
    public void RestoreState_業務のみ復元でReadyになる()
    {
        var tracker = CreateTracker(out _, out _);
        var business = new WorkEntry(Guid.NewGuid(), EntryType.BusinessStart,
            new DateOnly(2026, 7, 17), FixedNow, null, null, null, null, null, false, false, null);

        tracker.RestoreState(business, null);

        Assert.Equal(TrackerState.Ready, tracker.State);
        Assert.Equal(business, tracker.CurrentBusinessEntry);
        Assert.Null(tracker.CurrentWorkEntry);
    }

    [Fact]
    public void RestoreState_業務と作業の復元でRecordingになる()
    {
        var tracker = CreateTracker(out _, out _);
        var business = new WorkEntry(Guid.NewGuid(), EntryType.BusinessStart,
            new DateOnly(2026, 7, 17), FixedNow, null, null, null, null, null, false, false, null);
        var work = new WorkEntry(Guid.NewGuid(), EntryType.Work,
            new DateOnly(2026, 7, 17), FixedNow, null, "作業", "p", "c", null, false, false, null);

        tracker.RestoreState(business, work);

        Assert.Equal(TrackerState.Recording, tracker.State);
        Assert.Equal(work, tracker.CurrentWorkEntry);
    }

    [Fact]
    public void RestoreState_両方nullならIdleのまま()
    {
        var tracker = CreateTracker(out _, out _);
        tracker.RestoreState(null, null);
        Assert.Equal(TrackerState.Idle, tracker.State);
    }

    [Fact]
    public void RestoreState_作業のみ業務なしはInvalidOperationException()
    {
        var tracker = CreateTracker(out _, out _);
        var work = new WorkEntry(Guid.NewGuid(), EntryType.Work,
            new DateOnly(2026, 7, 17), FixedNow, null, "作業", "p", "c", null, false, false, null);

        Assert.Throws<InvalidOperationException>(() => tracker.RestoreState(null, work));
    }

    // ══ 特殊操作: ForceReset ══

    [Fact]
    public async Task ForceReset_状態チェックなしでIdleへ戻す()
    {
        var tracker = CreateTracker(out _, out _);
        await tracker.StartBusinessAsync(TestContext.Current.CancellationToken);
        await tracker.StartTaskAsync("作業", "p", "c",
            cancellationToken: TestContext.Current.CancellationToken);

        tracker.ForceReset();

        Assert.Equal(TrackerState.Idle, tracker.State);
        Assert.Null(tracker.CurrentBusinessEntry);
        Assert.Null(tracker.CurrentWorkEntry);
    }
}