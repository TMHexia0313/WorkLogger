using System.Text.Json.Serialization;

namespace WorkLogger.Models;

/// <summary>
/// current.json に保存される、進行中エントリの状態スナップショット。
/// </summary>
/// <param name="BusinessEntry">進行中の業務エントリ。Idle 状態の場合は null。</param>
/// <param name="WorkEntry">進行中の作業エントリ。Recording 状態以外は null。</param>
/// <param name="SavedAt">最終保存時刻（リカバリ時の推定終了時刻に利用）。</param>
/// <remarks>
/// <para>
/// アプリの異常終了時に current.json から読み込んで復旧に使う。
/// 正常な業務終了時は BusinessEntry と WorkEntry が両方 null になる。
/// </para>
/// <para>
/// 書き込みはアトミックパターン (temp → rename) で行う (ADR-0012)。
/// </para>
/// </remarks>
public record CurrentEntryState(
    WorkEntry? BusinessEntry,
    WorkEntry? WorkEntry,
    DateTimeOffset SavedAt
)
{
    /// <summary>
    /// 空の状態（Idle）を表す静的ファクトリメソッド。
    /// </summary>
    public static CurrentEntryState CreateEmpty(DateTimeOffset now) => new(
        BusinessEntry: null,
        WorkEntry: null,
        SavedAt: now
    );

    /// <summary>
    /// 未終了のエントリが存在するか判定する。
    /// </summary>
    [JsonIgnore]
    public bool HasUnfinishedEntry => BusinessEntry is not null || WorkEntry is not null;


}