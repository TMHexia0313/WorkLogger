using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests.Services;

public class BusinessDayCalculatorTests
{
    private static readonly TimeSpan Jst = TimeSpan.FromHours(9);

    private static DateTimeOffset At(int y, int mo, int d, int h, int mi, int s = 0)
        => new(y, mo, d, h, mi, s, Jst);

    // ── XMLドキュメントの公式例 (cutoffHour = 5) ──────────

    [Theory]
    [InlineData(2026, 7, 6, 9, 0, 2026, 7, 6)]   // 7/6 09:00 → 7/6
    [InlineData(2026, 7, 6, 23, 0, 2026, 7, 6)]   // 7/6 23:00 → 7/6
    [InlineData(2026, 7, 7, 3, 0, 2026, 7, 6)]   // 7/7 03:00 → 7/6 (cutoff前=前日)
    [InlineData(2026, 7, 7, 5, 0, 2026, 7, 7)]   // 7/7 05:00 → 7/7 (cutoff到達)
    public void CalcCurrentBusinessDate_ドキュメントの公式例どおり(
        int y, int mo, int d, int h, int mi, int ey, int emo, int ed)
    {
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(y, mo, d, h, mi), cutoffHour: 5);

        Assert.Equal(new DateOnly(ey, emo, ed), result);
    }

    // ── cutoff 境界 (ちょうど・直前) ──────────────────

    [Fact]
    public void CalcCurrentBusinessDate_cutoffちょうどは当日()
    {
        // 05:00:00 は「cutoff未満ではない」→ 当日
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 5, 0, 0), 5);
        Assert.Equal(new DateOnly(2026, 7, 7), result);
    }

    [Fact]
    public void CalcCurrentBusinessDate_cutoff直前は前日()
    {
        // 04:59:59 は cutoff未満 → 前日。ただし判定は now.Hour(=4) < 5 なので分秒は無関係
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 4, 59, 59), 5);
        Assert.Equal(new DateOnly(2026, 7, 6), result);
    }

    // ── cutoff の極値 (0 と 23) ──────────────────────

    [Fact]
    public void CalcCurrentBusinessDate_cutoff0なら常に当日()
    {
        // now.Hour < 0 は絶対に成立しない → 深夜0:00でも当日
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 0, 0, 0), 0);
        Assert.Equal(new DateOnly(2026, 7, 7), result);
    }

    [Fact]
    public void CalcCurrentBusinessDate_cutoff23なら22時台まで前日()
    {
        var before = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 22, 0, 0), 23);
        var after = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 23, 0, 0), 23);

        Assert.Equal(new DateOnly(2026, 7, 6), before); // 22時 < 23 → 前日
        Assert.Equal(new DateOnly(2026, 7, 7), after);  // 23時 = cutoff → 当日
    }

    // ── 月またぎ・年またぎ (AddDays(-1) の委譲確認) ──────

    [Fact]
    public void CalcCurrentBusinessDate_月またぎで前月末になる()
    {
        // 8/1 03:00 (cutoff前) → 7/31
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 8, 1, 3, 0, 0), 5);
        Assert.Equal(new DateOnly(2026, 7, 31), result);
    }

    [Fact]
    public void CalcCurrentBusinessDate_年またぎで前年末になる()
    {
        // 2026/1/1 03:00 (cutoff前) → 2025/12/31
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 1, 1, 3, 0, 0), 5);
        Assert.Equal(new DateOnly(2025, 12, 31), result);
    }

    [Fact]
    public void CalcCurrentBusinessDate_うるう年の3月1日未明は2月29日になる()
    {
        // 2028はうるう年。3/1 03:00 (cutoff前) → 2/29
        var result = BusinessDayCalculator.CalcCurrentBusinessDate(At(2028, 3, 1, 3, 0, 0), 5);
        Assert.Equal(new DateOnly(2028, 2, 29), result);
    }

    // ── cutoffHour 範囲外は例外 ───────────────────────

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    [InlineData(100)]
    public void CalcCurrentBusinessDate_cutoffが範囲外なら例外(int badCutoff)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => BusinessDayCalculator.CalcCurrentBusinessDate(At(2026, 7, 7, 9, 0, 0), badCutoff));

        Assert.Equal("cutoffHour", ex.ParamName);
    }

    // ── IsBusinessDayCrossover ───────────────────────

    [Fact]
    public void IsBusinessDayCrossover_同じ業務日ならfalse()
    {
        // 前回=7/7、現在 7/7 09:00 → 同じ
        var result = BusinessDayCalculator.IsBusinessDayCrossover(
            new DateOnly(2026, 7, 7), At(2026, 7, 7, 9, 0, 0), 5);

        Assert.False(result);
    }

    [Fact]
    public void IsBusinessDayCrossover_日付が変わっていればtrue()
    {
        // 前回=7/6、現在 7/7 09:00 → 跨ぎ
        var result = BusinessDayCalculator.IsBusinessDayCrossover(
            new DateOnly(2026, 7, 6), At(2026, 7, 7, 9, 0, 0), 5);

        Assert.True(result);
    }

    [Fact]
    public void IsBusinessDayCrossover_cutoff前は前日扱いなので跨ぎ検出されない()
    {
        // 前回=7/6、現在 7/7 03:00 (cutoff前→業務日は7/6) → 同じ = 跨ぎなし
        var result = BusinessDayCalculator.IsBusinessDayCrossover(
            new DateOnly(2026, 7, 6), At(2026, 7, 7, 3, 0, 0), 5);

        Assert.False(result);
    }

    // ── 現状仕様の記録 (=直すか別途ADRで判断する挙動) ──────

    [Fact]
    public void 現状仕様_計算はオフセットを無視し壁時計の時を使う()
    {
        // 🔴 同一の瞬間でも、渡すオフセットで業務日が変わる。
        //    2026-07-06 20:00 UTC == 2026-07-07 05:00 JST (同じ瞬間)
        var jst = new DateTimeOffset(2026, 7, 7, 5, 0, 0, Jst);           // Hour=5
        var utc = new DateTimeOffset(2026, 7, 6, 20, 0, 0, TimeSpan.Zero); // Hour=20 (同一瞬間)

        var fromJst = BusinessDayCalculator.CalcCurrentBusinessDate(jst, 5);
        var fromUtc = BusinessDayCalculator.CalcCurrentBusinessDate(utc, 5);

        // 同じ瞬間なのに結果が食い違う = 呼び出し側がJSTで渡す暗黙契約に依存
        Assert.Equal(new DateOnly(2026, 7, 7), fromJst);
        Assert.Equal(new DateOnly(2026, 7, 6), fromUtc);
        Assert.NotEqual(fromJst, fromUtc);
    }
}