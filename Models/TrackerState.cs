namespace WorkLogger.Models;

/// <summary>
/// <see cref="Services.TimeTracker"/> の状態を表す。
/// </summary>
/// <remarks>
/// <para>
/// 3 状態のシンプルな状態機械。DECISIONS.md の状態機械設計に基づく。
/// </para>
/// <para>
/// 状態遷移:
/// <list type="bullet">
///   <item><description><see cref="Idle"/> → <see cref="Ready"/>: 業務開始</description></item>
///   <item><description><see cref="Ready"/> → <see cref="Recording"/>: 作業開始</description></item>
///   <item><description><see cref="Recording"/> → <see cref="Ready"/>: 作業終了</description></item>
///   <item><description><see cref="Ready"/> → <see cref="Idle"/>: 業務終了</description></item>
///   <item><description><see cref="Recording"/> → <see cref="Idle"/>: 業務終了 (ADR-0021 参照、EndTask を連鎖実行)</description></item>
/// </list>
/// </para>
/// </remarks>
public enum TrackerState
{
    /// <summary>業務未開始。アプリ起動直後のデフォルト状態。</summary>
    Idle,

    /// <summary>業務中、作業は待機中（休憩、離席等）。</summary>
    Ready,

    /// <summary>業務中、かつ作業を記録中。</summary>
    Recording
}
