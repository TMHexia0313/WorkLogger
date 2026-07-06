using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 稼働記録の永続化を担うストレージサービスの契約。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 では JSONL ファイルによる実装 (<see cref="JsonLinesStorage"/>) を提供する。
/// 将来 SQLite 等への移行時は、この契約を維持したまま実装を差し替える (ADR-0003, ADR-0020 参照)。
/// </para>
/// <para>
/// 本サービスは追記オンリーの操作のみを提供する。過去エントリの変更・削除は対象外。
/// </para>
/// </remarks>
public interface IStorageService
{
    /// <summary>
    /// エントリを永続化ストレージに追記する。
    /// </summary>
    /// <param name="entry">追記対象のエントリ。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>非同期操作を表す <see cref="Task"/>。</returns>
    Task AppendAsync(WorkEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定業務日のエントリを読み込む。
    /// </summary>
    /// <param name="businessDate">対象業務日。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>該当業務日のエントリ一覧 (時刻昇順)。存在しない場合は空リスト。</returns>
    Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
        DateOnly businessDate,
        CancellationToken cancellationToken = default);
}