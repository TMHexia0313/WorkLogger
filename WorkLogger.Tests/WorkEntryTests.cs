using WorkLogger.Models;
using Xunit;

namespace WorkLogger.Tests.Models;

public class WorkEntryTests
{
    private static readonly TimeSpan Jst = TimeSpan.FromHours(9);
    private static readonly DateOnly D = new(2026, 7, 17);

    private static WorkEntry Create(DateTimeOffset start, DateTimeOffset? end)
        => new(
            Id: Guid.NewGuid(),
            Type: EntryType.Work,
            BusinessDate: D,
            StartTime: start,
            EndTime: end,
            Description: "作業",
            ProjectId: "proj-a",
            ActivityCategory: "開発",
            RedmineIssueId: "100",
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: null);

    [Fact]
    public void 生成_EndTimeがStartTimeより前_ArgumentExceptionを投げる()
    {
        // ADR-0035: 時系列の逆転は生成時点で拒否する。
        var start = new DateTimeOffset(D.Year, D.Month, D.Day, 10, 0, 0, Jst);
        var end = start.AddHours(-1); // 終了が開始より前

        var ex = Assert.Throws<ArgumentException>(() => Create(start, end));
        Assert.Equal("EndTime", ex.ParamName);
    }

    [Fact]
    public void 生成_EndTimeがStartTimeと同一_許可される()
    {
        // 0 分作業は逆転ではないので許可 (後段で 0 時間ドロップ)。
        var start = new DateTimeOffset(D.Year, D.Month, D.Day, 10, 0, 0, Jst);
        var entry = Create(start, start);
        Assert.Equal(TimeSpan.Zero, entry.Duration);
    }

    [Fact]
    public void 生成_EndTimeがStartTimeより後_許可される()
    {
        var start = new DateTimeOffset(D.Year, D.Month, D.Day, 9, 0, 0, Jst);
        var entry = Create(start, start.AddHours(1.5));
        Assert.Equal(TimeSpan.FromHours(1.5), entry.Duration);
    }

    [Fact]
    public void 生成_EndTimeがnull_進行中は許可される()
    {
        var start = new DateTimeOffset(D.Year, D.Month, D.Day, 9, 0, 0, Jst);
        var entry = Create(start, null);
        Assert.True(entry.IsInProgress);
        Assert.Null(entry.Duration);
    }
}