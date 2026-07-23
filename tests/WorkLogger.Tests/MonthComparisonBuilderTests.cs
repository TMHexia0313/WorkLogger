using WorkLogger.Models;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class MonthComparisonBuilderTests
{
    private static SummaryResult Result(params ProjectSummary[] projects)
        => new(
            PeriodFrom: default, PeriodTo: default,
            ProjectSummaries: projects,
            TotalWorkMinutes: projects.Sum(p => p.TotalMinutes),
            TotalBusinessMinutes: 0,
            TotalWorkEntryCount: projects.Sum(p => p.EntryCount),
            SkippedEntryCount: 0);

    private static ProjectSummary Proj(string id, string name, double minutes)
        => new(id, name, minutes, System.Array.Empty<ActivitySummary>(), 1);

    [Fact]
    public void 両月にあるプロジェクト_差分と比率が算出される()
    {
        var cur = Result(Proj("p1", "案件A", 120));
        var prev = Result(Proj("p1", "案件A", 100));

        var r = MonthComparisonBuilder.Build(cur, prev);

        var a = Assert.Single(r.ByProject);
        Assert.Equal(20, a.DiffMinutes);
        Assert.Equal(20.0, a.RatioPercent!.Value, 3);   // +20%
    }

    [Fact]
    public void 当月のみ_新規_比率はnull()
    {
        var cur = Result(Proj("p2", "案件B", 60));
        var prev = Result(); // 前月なし

        var r = MonthComparisonBuilder.Build(cur, prev);

        var b = Assert.Single(r.ByProject);
        Assert.True(b.IsNewThisMonth);
        Assert.Null(b.RatioPercent);
        Assert.Equal(60, b.DiffMinutes);
    }

    [Fact]
    public void 前月のみ_消滅_行が残り比率はマイナス100()
    {
        var cur = Result(); // 当月なし
        var prev = Result(Proj("p3", "案件C", 80));

        var r = MonthComparisonBuilder.Build(cur, prev);

        var c = Assert.Single(r.ByProject);
        Assert.True(c.IsGoneThisMonth);
        Assert.Equal(-80, c.DiffMinutes);
        Assert.Equal(-100.0, c.RatioPercent!.Value, 3);
    }

    [Fact]
    public void 総計の前月比が算出される()
    {
        var cur = Result(Proj("p1", "A", 100), Proj("p2", "B", 50));
        var prev = Result(Proj("p1", "A", 100));

        var r = MonthComparisonBuilder.Build(cur, prev);

        Assert.Equal(150, r.Total.CurrentMinutes);
        Assert.Equal(100, r.Total.PreviousMinutes);
        Assert.Equal(50, r.Total.DiffMinutes);
    }

    [Fact]
    public void プロジェクト別は差分の降順で並ぶ()
    {
        var cur = Result(Proj("p1", "A", 100), Proj("p2", "B", 200));
        var prev = Result(Proj("p1", "A", 50), Proj("p2", "B", 190));
        // 差分: p1=+50, p2=+10 → p1 が先頭

        var r = MonthComparisonBuilder.Build(cur, prev);

        Assert.Equal("p1", r.ByProject[0].ProjectId);
        Assert.Equal("p2", r.ByProject[1].ProjectId);
    }
}