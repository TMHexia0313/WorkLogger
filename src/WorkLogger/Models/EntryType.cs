namespace WorkLogger.Models;

/// <summary>
/// エントリの種別を表す。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 では <see cref="Work"/> と <see cref="BusinessStart"/> のみ使用する。
/// <see cref="BusinessEnd"/> は ADR-0009 により未使用（BusinessStart/End はペア管理）。
/// <see cref="Break"/> は Phase 5 以降で使用予定。
/// </para>
/// </remarks>
public enum EntryType
{
    /// <summary>通常の作業エントリ。</summary>
    Work,

    /// <summary>業務開始マーク。EndTime に業務終了時刻を格納する（ペア管理）。</summary>
    BusinessStart,

    /// <summary>未使用（ADR-0009 参照）。将来の互換性のため定義のみ残す。</summary>
    BusinessEnd,

    /// <summary>休憩エントリ。Phase 5 以降で使用予定。</summary>
    Break
}