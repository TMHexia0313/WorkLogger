using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests.Services;

public class TimeEntryAggregatorTests
{
    private static readonly TimeSpan Jst = TimeSpan.FromHours(9);

    // ── 手書き fake ───────────────────────────────

    /// <summary>業務日→エントリ の辞書を返すだけの最小 fake。</summary>
    private sealed class FakeStorage : IStorageService
    {
        private readonly Dictionary<DateOnly, IReadOnlyList<WorkEntry>> _byDate;
        public FakeStorage(IEnumerable<WorkEntry> entries)
            => _byDate = entries.GroupBy(e => e.BusinessDate)
                                .ToDictionary(g => g.Key, g => (IReadOnlyList<WorkEntry>)g.ToList());

        public Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
            DateOnly businessDate, CancellationToken ct = default)
            => Task.FromResult(_byDate.TryGetValue(businessDate, out var list)
                ? list
                : (IReadOnlyList<WorkEntry>)Array.Empty<WorkEntry>());

        // AggregateAsync では呼ばれない
        public Task AppendAsync(WorkEntry entry, CancellationToken ct = default)
            => throw new NotImplementedException();
        public Task OverwriteByBusinessDateAsync(
            DateOnly businessDate, IReadOnlyList<WorkEntry> entries, CancellationToken ct = default)
            => throw new NotImplementedException();
    }

    /// <summary>プロジェクト一覧を返すだけの最小 fake。</summary>
    private sealed class FakeProjectRepo : IProjectRepository
    {
        private readonly IReadOnlyList<ProjectMaster> _projects;
        public FakeProjectRepo(params ProjectMaster[] projects) => _projects = projects;

        public Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(CancellationToken ct = default)
            => Task.FromResult(_projects);

        public Task SaveAsync(IReadOnlyList<ProjectMaster> projects, CancellationToken ct = default)
            => throw new NotImplementedException();
    }

    // ── テストデータ生成ヘルパー ────────────────────

    private static readonly DateOnly D = new(2026, 7, 17);

    /// <summary>Work エントリを最小指定で作る。既定は「集計対象になる」状態。</summary>
    private static WorkEntry Work(
        DateOnly? businessDate = null,
        int startHour = 9,
        double durationHours = 1.0,
        string? redmineIssueId = "100",
        bool synced = false,
        EntryType type = EntryType.Work,
        bool hasEnd = true,
        string? description = "作業",
        string? projectId = "proj-a",
        string? activityCategory = "開発",
        bool isBackground = false)
    {
        var bd = businessDate ?? D;
        var start = new DateTimeOffset(bd.Year, bd.Month, bd.Day, startHour, 0, 0, Jst);
        DateTimeOffset? end = hasEnd
            ? start.AddHours(durationHours)
            : null;

        return new WorkEntry(
            Id: Guid.NewGuid(),
            Type: type,
            BusinessDate: bd,
            StartTime: start,
            EndTime: end,
            Description: description,
            ProjectId: projectId,
            ActivityCategory: activityCategory,
            RedmineIssueId: redmineIssueId,
            SyncedToRedmine: synced,
            IsBackground: isBackground,
            Notes: null);
    }

    private static ProjectMaster Project(string id, string displayName)
        => new(id, displayName, RedmineProjectId: null, Activities: Array.Empty<Activity>());

    private static TimeEntryAggregator BuildSut(
        IEnumerable<WorkEntry> entries, params ProjectMaster[] projects)
        => new(new FakeStorage(entries), new FakeProjectRepo(projects));

    private static Task<IReadOnlyList<TimeEntrySubmission>> Run(
        TimeEntryAggregator sut, int activityId = 15)
        => sut.AggregateAsync(D, D, activityId, TestContext.Current.CancellationToken);

    // ── 正常系：合算 ───────────────────────────────

    [Fact]
    public async Task 同一業務日_同一issueは1件に合算される()
    {
        var sut = BuildSut(new[]
        {
            Work(startHour: 9,  durationHours: 1.0, redmineIssueId: "100"),
            Work(startHour: 13, durationHours: 2.5, redmineIssueId: "100"),
        });

        var result = await sut.AggregateAsync(D, D, 15, TestContext.Current.CancellationToken);

        var s = Assert.Single(result);
        Assert.Equal("100", s.IssueId);
        Assert.Equal(3.5, s.Hours);
        Assert.Equal(D, s.SpentOn);
    }

    [Fact]
    public async Task 別issueは別レコードに分かれる()
    {
        var sut = BuildSut(new[]
        {
            Work(redmineIssueId: "100", durationHours: 1.0),
            Work(redmineIssueId: "200", durationHours: 2.0),
        });

        var result = await sut.AggregateAsync(D, D, 15, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
        Assert.Equal("100", result[0].IssueId);
        Assert.Equal("200", result[1].IssueId);
    }

    [Fact]
    public async Task 別業務日は別レコードに分かれる()
    {
        var d2 = D.AddDays(1);
        var sut = BuildSut(new[]
        {
            Work(businessDate: D,  redmineIssueId: "100", durationHours: 1.0),
            Work(businessDate: d2, redmineIssueId: "100", durationHours: 2.0),
        });

        var result = await sut.AggregateAsync(D, d2, 15, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
        Assert.All(result, s => Assert.Equal("100", s.IssueId));
        Assert.Equal(D, result[0].SpentOn);
        Assert.Equal(d2, result[1].SpentOn);
    }

    // ── フィルタリング ─────────────────────────────

    [Fact]
    public async Task 同期済みは除外される()
    {
        var sut = BuildSut(new[] { Work(synced: true) });
        Assert.Empty(await Run(sut));
    }

    [Fact]
    public async Task EndTimeがnull_進行中は除外される()
    {
        var sut = BuildSut(new[] { Work(hasEnd: false) });
        Assert.Empty(await Run(sut));
    }

    [Fact]
    public async Task RedmineIssueIdが空や空白は除外される()
    {
        var sut = BuildSut(new[]
        {
            Work(redmineIssueId: null),
            Work(redmineIssueId: ""),
            Work(redmineIssueId: "   "),
        });
        Assert.Empty(await Run(sut));
    }

    [Fact]
    public async Task Work以外の種別は除外される()
    {
        var sut = BuildSut(new[] { Work(type: EntryType.BusinessStart) });
        Assert.Empty(await Run(sut));
    }

    // ── Comments 結合 ─────────────────────────────

    [Fact]
    public async Task Comments_複数Descriptionがセミコロンで結合される()
    {
        var sut = BuildSut(new[]
        {
            Work(redmineIssueId: "100", description: "設計"),
            Work(redmineIssueId: "100", description: "レビュー"),
        });

        var s = Assert.Single(await Run(sut));
        Assert.Equal("設計; レビュー", s.Comments);
    }

    [Fact]
    public async Task Comments_空やnullのDescriptionは結合から除外される()
    {
        var sut = BuildSut(new[]
        {
            Work(redmineIssueId: "100", description: "設計"),
            Work(redmineIssueId: "100", description: ""),
            Work(redmineIssueId: "100", description: null),
            Work(redmineIssueId: "100", description: "   "),
        });

        var s = Assert.Single(await Run(sut));
        Assert.Equal("設計", s.Comments);
    }

    // ── プロジェクト名解決 ─────────────────────────

    [Fact]
    public async Task ProjectDisplayName_マスタから解決される()
    {
        var sut = BuildSut(
            new[] { Work(projectId: "proj-a") },
            Project("proj-a", "サンプル案件A"));

        var s = Assert.Single(await Run(sut));
        Assert.Equal("サンプル案件A", s.ProjectDisplayName);
    }

    [Fact]
    public async Task ProjectDisplayName_マスタ未登録ならProjectIdにフォールバックする()
    {
        var sut = BuildSut(new[] { Work(projectId: "unknown-proj") }); // マスタ空

        var s = Assert.Single(await Run(sut));
        Assert.Equal("unknown-proj", s.ProjectDisplayName);
    }

    // ── 並び順 ─────────────────────────────────────

    [Fact]
    public async Task 並び順はSpentOn昇順_次にIssueId昇順()
    {
        var d2 = D.AddDays(1);
        var sut = BuildSut(new[]
        {
            Work(businessDate: d2, redmineIssueId: "200"),
            Work(businessDate: D,  redmineIssueId: "200"),
            Work(businessDate: D,  redmineIssueId: "100"),
        });

        var result = await sut.AggregateAsync(D, d2, 15, TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Count);
        Assert.Equal((D, "100"), (result[0].SpentOn, result[0].IssueId));
        Assert.Equal((D, "200"), (result[1].SpentOn, result[1].IssueId));
        Assert.Equal((d2, "200"), (result[2].SpentOn, result[2].IssueId));
    }

    // ── ActivityId / SourceEntryIds ────────────────

    [Fact]
    public async Task ActivityIdは引数のデフォルトが入る()
    {
        var sut = BuildSut(new[] { Work() });
        var s = Assert.Single(await sut.AggregateAsync(D, D, defaultActivityId: 42, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(42, s.ActivityId);
    }

    [Fact]
    public async Task SourceEntryIdsに合算元の全Idが入る()
    {
        var e1 = Work(redmineIssueId: "100");
        var e2 = Work(redmineIssueId: "100");
        var sut = BuildSut(new[] { e1, e2 });

        var s = Assert.Single(await Run(sut));
        Assert.Equal(2, s.SourceEntryIds.Count);
        Assert.Contains(e1.Id, s.SourceEntryIds);
        Assert.Contains(e2.Id, s.SourceEntryIds);
    }

    // ── 境界・現状仕様の記録 ───────────────────────

    [Fact]
    public async Task 合計0時間のグループはドロップされる()
    {
        // Duration 0 のエントリのみ → Hours=0 → Where(s => s.Hours > 0) で消える
        var sut = BuildSut(new[] { Work(durationHours: 0.0) });
        Assert.Empty(await Run(sut));
    }

    [Fact]
    public async Task Hours_小数2桁に丸められる()
    {
        // 1分 = 1/60 h = 0.016666... → 0.02
        var sut = BuildSut(new[] { Work(durationHours: 1.0 / 60.0) });
        var s = Assert.Single(await Run(sut));
        Assert.Equal(0.02, s.Hours);
    }

    [Fact]
    public async Task Hours_中間値は四捨五入される_AwayFromZero()
    {
        // ADR-0038: Math.Round を MidpointRounding.AwayFromZero に変更。
        //   7.5 分 = 0.125h の midpoint は 0.13 に丸める (銀行丸めの 0.12 ではない)。
        var sut = BuildSut(new[] { Work(durationHours: 0.125) });
        var s = Assert.Single(await Run(sut));
        Assert.Equal(0.13, s.Hours);
    }

    [Fact]
    public async Task 仕様_IsBackgroundの背景タスクも合算対象になる_除外しない()
    {
        // ADR-0037 (確定仕様): IsBackground は集計から除外しない。
        //   二重計上が不要なら、ユーザが履歴編集で該当エントリを削除する運用とする。
        var sut = BuildSut(new[]
        {
            Work(redmineIssueId: "100", durationHours: 1.0, isBackground: false),
            Work(redmineIssueId: "100", durationHours: 1.0, isBackground: true),
        });
        var s = Assert.Single(await Run(sut));
        Assert.Equal(2.0, s.Hours); // 背景ぶんも足される (意図した仕様)
    }

    // [削除] 現状仕様_負Durationが混じると... 
    //   ADR-0035 で WorkEntry 生成時に start>end を拒否するため到達不能。
    //   検証責務は WorkEntryTests へ移管。
    //[Fact]
    //public async Task 現状仕様_負Durationが混じると合計が減り0以下ならドロップされる()
    //{
    //    // 🔴 start > end のエントリを弾かない。負の Duration がそのまま合算に混じる。
    //    var start = new DateTimeOffset(D.Year, D.Month, D.Day, 10, 0, 0, Jst);
    //    var reversed = new WorkEntry(
    //        Id: Guid.NewGuid(), Type: EntryType.Work, BusinessDate: D,
    //        StartTime: start, EndTime: start.AddHours(-1), // 終了が開始より前
    //        Description: "逆転", ProjectId: "proj-a", ActivityCategory: "開発",
    //        RedmineIssueId: "100", SyncedToRedmine: false, IsBackground: false, Notes: null);

    //    var sut = BuildSut(new[]
    //    {
    //        Work(redmineIssueId: "100", durationHours: 1.0), // +1.0
    //        reversed,                                        // -1.0
    //    });

    //    // 合計 0.0 → Where(Hours > 0) でグループごと消える
    //    Assert.Empty(await Run(sut));
    //}
}