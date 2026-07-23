using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class WeekOfMonthCalculatorTests
{
    // 2026-07-01 は水曜。→ 週の月曜は 2026-06-29 (前月に食い込む)
    [Fact]
    public void MondayOf_水曜日_同週の月曜を返す()
    {
        var monday = WeekOfMonthCalculator.MondayOf(new DateOnly(2026, 7, 1));
        Assert.Equal(new DateOnly(2026, 6, 29), monday);
    }

    [Fact]
    public void MondayOf_月曜日_自分自身を返す()
    {
        var d = new DateOnly(2026, 7, 6); // 月曜
        Assert.Equal(d, WeekOfMonthCalculator.MondayOf(d));
    }

    [Fact]
    public void MondayOf_日曜日_その週の月曜を返す()
    {
        // 2026-07-05 は日曜 → 月曜は 6/29
        Assert.Equal(new DateOnly(2026, 6, 29),
            WeekOfMonthCalculator.MondayOf(new DateOnly(2026, 7, 5)));
    }

    [Theory]
    [InlineData(2026, 7, 1, 1)]   // 水 (第1週、月曜は前月)
    [InlineData(2026, 7, 5, 1)]   // 日 (まだ第1週)
    [InlineData(2026, 7, 6, 2)]   // 月 (第2週の頭)
    [InlineData(2026, 7, 13, 3)]  // 月 (第3週)
    [InlineData(2026, 7, 31, 5)]  // 金 (第5週)
    public void WeekOfMonth_月内の各日が正しい週番号になる(int y, int m, int d, int expected)
    {
        Assert.Equal(expected, WeekOfMonthCalculator.WeekOfMonth(new DateOnly(y, m, d)));
    }
}