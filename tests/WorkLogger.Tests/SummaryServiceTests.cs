using WorkLogger.Models;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class SummaryServiceTests
{
    // ── fake: IStorageService (業務日→エントリ の辞書を返す) ──
    private sealed class FakeStorage : IStorageService
    {
        private readonly Dictionary<DateOnly, List<WorkEntry>> _byDate = new();

        public void Add(WorkEntry entry)
        {
            if (!_byDate.TryGetValue(entry.BusinessDate, out var list))
                _byDate[entry.BusinessDate] = list = new List<WorkEntry>();
            list.Add(entry);
        }

        public Task AppendAsync(WorkEntry entry, CancellationToken ct = default)
        {
            Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
            DateOnly businessDate, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WorkEntry>>(
                _byDate.TryGetValue(businessDate, out var list)
                    ? list
                    : Array.Empty<WorkEntry>());

        public Task OverwriteByBusinessDateAsync(
            DateOnly businessDate, IReadOnlyList<WorkEntry> entries, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    // ── fake: IProjectRepository (仕込んだマスタを返す) ──
    private sealed class FakeProjectRepo : IProjectRepository
    {
        private readonly IReadOnlyList<ProjectMaster> _projects;
        public FakeProjectRepo(IReadOnlyList<ProjectMaster> projects) => _projects = projects;

        public Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(CancellationToken ct = default)
            => Task.FromResult(_projects);

        public Task SaveAsync(IReadOnlyList<ProjectMaster> projects, CancellationToken ct = default)
            => Task.CompletedTask;
    }

    // ── ヘルパ ──
    private static readonly DateOnly D = new(2026, 7, 17);
    private static readonly TimeSpan JST = TimeSpan.FromHours(9);

    // 指定分数の Work エントリを作る (business date = D)
    private static WorkEntry Work(
        string projectId, string activity, int minutes,
        DateOnly? date = null, int startHour = 9)
    {
        var bd = date ?? D;
        var start = new DateTimeOffset(bd.Year, bd.Month, bd.Day, startHour, 0, 0, JST);
        return new WorkEntry(
            Guid.NewGuid(), EntryType.Work, bd,
            start, start.AddMinutes(minutes),
            "作業", projectId, activity, null, false, false, null);
    }

    // 進行中 (EndTime null) の Work
    private static WorkEntry WorkOngoing(string projectId, string activity, DateOnly? date = null)
    {
        var bd = date ?? D;
        var start = new DateTimeOffset(bd.Year, bd.Month, bd.Day, 9, 0, 0, JST);
        return new WorkEntry(
            Guid.NewGuid(), EntryType.Work, bd,
            start, null, "進行中", projectId, activity, null, false, false, null);
    }

    // 指定分数の BusinessStart
    private static WorkEntry Business(int minutes, DateOnly? date = null)
    {
        var bd = date ?? D;
        var start = new DateTimeOffset(bd.Year, bd.Month, bd.Day, 8, 0, 0, JST);
        return new WorkEntry(
            Guid.NewGuid(), EntryType.BusinessStart, bd,
            start, start.AddMinutes(minutes),
            null, null, null, null, false, false, null);
    }

    private static readonly IReadOnlyList<ProjectMaster> Projects = new[]
    {
        new ProjectMaster("proj-1", "案件A", null, Array.Empty<Activity>(), true, null),
        new ProjectMaster("proj-2", "案件B", null, Array.Empty<Activity>(), true, null),
    };

    private static SummaryService CreateSut(FakeStorage storage,
        IReadOnlyList<ProjectMaster>? projects = null)
        => new(storage, new FakeProjectRepo(projects ?? Projects));

    private static (DateTimeOffset from, DateTimeOffset to) Period(DateOnly? f = null, DateOnly? t = null)
    {
        var from = (f ?? D);
        var to = (t ?? D);
        return (new DateTimeOffset(from.Year, from.Month, from.Day, 0, 0, 0, JST),
                new DateTimeOffset(to.Year, to.Month, to.Day, 23, 59, 59, JST));
    }

    // ══ プロジェクト別集計 ══

    [Fact]
    public async Task 同一プロジェクトの複数作業が合算される()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60));
        storage.Add(Work("proj-1", "開発", 30));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        var p = Assert.Single(result.ProjectSummaries);
        Assert.Equal("proj-1", p.ProjectId);
        Assert.Equal(90, p.TotalMinutes);
        Assert.Equal(2, p.EntryCount);
        Assert.Equal(90, result.TotalWorkMinutes);
    }

    [Fact]
    public async Task 複数プロジェクトが作業時間の降順で並ぶ()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 30));
        storage.Add(Work("proj-2", "設計", 90));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.ProjectSummaries.Count);
        Assert.Equal("proj-2", result.ProjectSummaries[0].ProjectId); // 90分が先頭
        Assert.Equal("proj-1", result.ProjectSummaries[1].ProjectId);
    }

    // ══ 作業分類別集計 ══

    [Fact]
    public async Task 作業分類別に内訳が集計され降順で並ぶ()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 30));
        storage.Add(Work("proj-1", "会議", 60));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        var p = Assert.Single(result.ProjectSummaries);
        Assert.Equal(2, p.ActivitySummaries.Count);
        Assert.Equal("会議", p.ActivitySummaries[0].ActivityCategory); // 60分が先頭
        Assert.Equal(60, p.ActivitySummaries[0].TotalMinutes);
        Assert.Equal("開発", p.ActivitySummaries[1].ActivityCategory);
    }

    [Fact]
    public async Task プロジェクト合計と作業分類合計は一致する()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 30));
        storage.Add(Work("proj-1", "会議", 60));
        storage.Add(Work("proj-1", "開発", 15));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        var p = Assert.Single(result.ProjectSummaries);
        Assert.Equal(p.TotalMinutes, p.ActivitySummaries.Sum(a => a.TotalMinutes));
    }

    // ══ EndTime null スキップ ══

    [Fact]
    public async Task 進行中エントリはスキップされ集計から除外される()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60));
        storage.Add(WorkOngoing("proj-1", "開発")); // EndTime null
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.SkippedEntryCount);
        Assert.Equal(1, result.TotalWorkEntryCount);
        Assert.Equal(60, result.TotalWorkMinutes); // 進行中は加算されない
    }

    // ══ 業務時間 vs 作業時間 ══

    [Fact]
    public async Task 業務時間と作業時間が別集計され空白時間が算出される()
    {
        var storage = new FakeStorage();
        storage.Add(Business(480));            // 業務 8時間
        storage.Add(Work("proj-1", "開発", 300)); // 作業 5時間
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal(480, result.TotalBusinessMinutes);
        Assert.Equal(300, result.TotalWorkMinutes);
        Assert.Equal(3.0, result.GapHours); // (480-300)/60 = 3時間の空白
    }

    // ══ 表示名解決 ══

    [Fact]
    public async Task プロジェクト表示名がマスタから解決される()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal("案件A", result.ProjectSummaries[0].ProjectDisplayName);
    }

    [Fact]
    public async Task マスタ未登録のプロジェクトIDはそのまま表示名になる()
    {
        var storage = new FakeStorage();
        storage.Add(Work("unknown-proj", "開発", 60));
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal("unknown-proj", result.ProjectSummaries[0].ProjectDisplayName);
    }

    // ══ 未設定の扱い ══

    [Fact]
    public async Task ProjectIdがnullの作業は未設定に分類される()
    {
        var storage = new FakeStorage();
        var e = new WorkEntry(Guid.NewGuid(), EntryType.Work, D,
            new DateTimeOffset(2026, 7, 17, 9, 0, 0, JST),
            new DateTimeOffset(2026, 7, 17, 10, 0, 0, JST),
            "作業", null, null, null, false, false, null);
        storage.Add(e);
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal("(未設定)", result.ProjectSummaries[0].ProjectId);
        Assert.Equal("(未設定)", result.ProjectSummaries[0].ActivitySummaries[0].ActivityCategory);
    }

    // ══ 空データ ══

    [Fact]
    public async Task エントリが無い期間は空の集計を返す()
    {
        var storage = new FakeStorage();
        var sut = CreateSut(storage);
        var (from, to) = Period();

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Empty(result.ProjectSummaries);
        Assert.Equal(0, result.TotalWorkMinutes);
        Assert.Equal(0, result.TotalBusinessMinutes);
        Assert.Equal(0, result.SkippedEntryCount);
    }

    // ══ 期間読み込み (複数業務日) ══

    [Fact]
    public async Task 複数業務日にまたがるエントリが集計される()
    {
        var d2 = new DateOnly(2026, 7, 18);
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60, date: D));
        storage.Add(Work("proj-1", "開発", 30, date: d2));
        var sut = CreateSut(storage);
        var (from, to) = Period(D, d2); // 7/17〜7/18

        var result = await sut.SummarizeAsync(from, to, TestContext.Current.CancellationToken);

        Assert.Equal(90, result.TotalWorkMinutes); // 両日合算
        Assert.Equal(2, result.TotalWorkEntryCount);
    }

    // ══ 週次集計 (ADR-0043) ══
    [Fact]
    public async Task 週次_同一週内の複数日が合算され第N週になる()
    {
        var storage = new FakeStorage();
        // 2026-07: 7/6(月)と7/8(水) は同じ第2週
        storage.Add(Work("proj-1", "開発", 60, date: new DateOnly(2026, 7, 6)));
        storage.Add(Work("proj-1", "開発", 30, date: new DateOnly(2026, 7, 8)));
        var sut = CreateSut(storage);

        var weeks = await sut.SummarizeWeeklyAsync(2026, 7, TestContext.Current.CancellationToken);

        var w = Assert.Single(weeks);
        Assert.Equal(2, w.WeekOfMonth);
        Assert.Equal(90, w.TotalWorkMinutes);
        Assert.Equal(new DateOnly(2026, 7, 6), w.WeekStart);
    }

    [Fact]
    public async Task 週次_週境界で別の週に分かれる()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60, date: new DateOnly(2026, 7, 5)));  // 日=第1週
        storage.Add(Work("proj-1", "開発", 30, date: new DateOnly(2026, 7, 6)));  // 月=第2週
        var sut = CreateSut(storage);

        var weeks = await sut.SummarizeWeeklyAsync(2026, 7, TestContext.Current.CancellationToken);

        Assert.Equal(2, weeks.Count);
        Assert.Equal(1, weeks[0].WeekOfMonth);   // WeekStart 昇順
        Assert.Equal(2, weeks[1].WeekOfMonth);
    }

    [Fact]
    public async Task 週次_進行中エントリはスキップされる()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 60, date: new DateOnly(2026, 7, 6)));
        storage.Add(WorkOngoing("proj-1", "開発", date: new DateOnly(2026, 7, 6)));
        var sut = CreateSut(storage);

        var weeks = await sut.SummarizeWeeklyAsync(2026, 7, TestContext.Current.CancellationToken);

        var w = Assert.Single(weeks);
        Assert.Equal(60, w.TotalWorkMinutes);   // 進行中は加算されない
        Assert.Equal(1, w.EntryCount);
    }

    // ══ 前月比 (ADR-0043) ══
    [Fact]
    public async Task 前月比_当月と前月の総計が比較される()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-1", "開発", 120, date: new DateOnly(2026, 7, 6)));  // 当月
        storage.Add(Work("proj-1", "開発", 100, date: new DateOnly(2026, 6, 8)));  // 前月
        var sut = CreateSut(storage);

        var r = await sut.CompareWithPreviousMonthAsync(2026, 7, TestContext.Current.CancellationToken);

        Assert.Equal(120, r.Total.CurrentMinutes);
        Assert.Equal(100, r.Total.PreviousMinutes);
        Assert.Equal(20, r.Total.DiffMinutes);
    }

    [Fact]
    public async Task 前月比_当月のみのプロジェクトは新規扱い()
    {
        var storage = new FakeStorage();
        storage.Add(Work("proj-2", "設計", 60, date: new DateOnly(2026, 7, 6)));  // 当月のみ
        var sut = CreateSut(storage);

        var r = await sut.CompareWithPreviousMonthAsync(2026, 7, TestContext.Current.CancellationToken);

        var b = Assert.Single(r.ByProject);
        Assert.True(b.IsNewThisMonth);
        Assert.Null(b.RatioPercent);
    }

}