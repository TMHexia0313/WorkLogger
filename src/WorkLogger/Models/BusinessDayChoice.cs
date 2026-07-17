namespace WorkLogger.Models;

/// <summary>
/// 業務日跨ぎ検出時のユーザーの選択。
/// </summary>
/// <remarks>
/// 前日の業務終了を忘れた状態で新業務日に起動した際、
/// BusinessDayDialog でユーザーに提示される 3 択の選択肢。
/// </remarks>
public enum BusinessDayChoice
{
    /// <summary>昨日 23:59 で業務終了扱いにして、新規開始 (推奨)。</summary>
    EndYesterdayAt2359,

    /// <summary>昨日 22:00 で業務終了扱いにして、新規開始。</summary>
    EndYesterdayAt2200,

    /// <summary>昨日の業務として続行 (深夜作業扱い)。</summary>
    ContinueAsYesterday
}