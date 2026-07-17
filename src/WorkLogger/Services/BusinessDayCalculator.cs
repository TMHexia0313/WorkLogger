namespace WorkLogger.Services;

/// <summary>
/// 業務日の計算を担うユーティリティ (ADR-0007, ADR-0008 参照)。
/// </summary>
/// <remarks>
/// <para>
/// 業務日 (BusinessDate) は "業務開始時刻の日付" を基準とし、
/// businessDayCutoffHour (デフォルト 5 時) を境に日付が切り替わる。
/// </para>
/// <para>
/// 例 (cutoffHour = 5):
/// - 7/6 09:00 → 業務日 2026-07-06
/// - 7/6 23:00 → 業務日 2026-07-06
/// - 7/7 03:00 → 業務日 2026-07-06 (cutoff 前、前日扱い)
/// - 7/7 05:00 → 業務日 2026-07-07 (cutoff 到達)
/// </para>
/// <para>
/// 純粋関数として実装 (static クラス、インスタンス状態なし)。
/// テスト容易性のため時刻は引数で受け取る。
/// </para>
/// </remarks>
public static class BusinessDayCalculator
{
    /// <summary>
    /// 指定時刻における「現在の業務日」を算出する。
    /// </summary>
    /// <param name="now">現在時刻。</param>
    /// <param name="cutoffHour">業務日の切り替わり時刻 (時、0-23)。</param>
    /// <returns>
    /// <paramref name="now"/> の時刻が <paramref name="cutoffHour"/> 未満なら前日、
    /// それ以外は当日の業務日。
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="cutoffHour"/> が 0-23 の範囲外の場合。
    /// </exception>
    public static DateOnly CalcCurrentBusinessDate(DateTimeOffset now, int cutoffHour)
    {
        if (cutoffHour < 0 || cutoffHour > 23)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cutoffHour),
                $"cutoffHour は 0-23 の範囲で指定してください。指定値: {cutoffHour}");
        }

        if (now.Hour < cutoffHour)
        {
            return DateOnly.FromDateTime(now.DateTime.AddDays(-1));
        }
        return DateOnly.FromDateTime(now.DateTime);
    }

    /// <summary>
    /// 前回の業務日と現在の業務日が異なるか判定する (深夜跨ぎ検出)。
    /// </summary>
    /// <param name="previousBusinessDate">前回の業務日 (current.json の businessEntry から)。</param>
    /// <param name="now">現在時刻。</param>
    /// <param name="cutoffHour">業務日の切り替わり時刻。</param>
    /// <returns>異なる = 深夜跨ぎ発生の場合 true。</returns>
    public static bool IsBusinessDayCrossover(
        DateOnly previousBusinessDate,
        DateTimeOffset now,
        int cutoffHour)
    {
        var currentBusinessDate = CalcCurrentBusinessDate(now, cutoffHour);
        return previousBusinessDate != currentBusinessDate;
    }
}