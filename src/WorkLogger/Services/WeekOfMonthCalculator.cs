namespace WorkLogger.Services;

/// <summary>
/// 月曜始まりの「その月の第 N 週」を算出する純粋ロジック (ADR-0043 想定)。
/// </summary>
public static class WeekOfMonthCalculator
{
    /// <summary>その週の月曜日を返す。</summary>
    public static DateOnly MondayOf(DateOnly date)
    {
        // DayOfWeek: Sunday=0..Saturday=6。月曜起点のオフセットへ変換。
        int offset = ((int)date.DayOfWeek + 6) % 7;   // Mon=0, Sun=6
        return date.AddDays(-offset);
    }

    /// <summary>
    /// その月の第 N 週 (1 始まり)。月初を含む週を第1週とし、以降月曜ごとに +1。
    /// </summary>
    public static int WeekOfMonth(DateOnly date)
    {
        var firstOfMonth = new DateOnly(date.Year, date.Month, 1);
        var firstMonday = MondayOf(firstOfMonth);       // 月初週の月曜 (前月に食い込む場合あり)
        var thisMonday = MondayOf(date);
        return (thisMonday.DayNumber - firstMonday.DayNumber) / 7 + 1;
    }
}