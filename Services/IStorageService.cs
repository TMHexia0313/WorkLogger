using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 稼働記録の永続化を担うストレージサービスの契約。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 では JSONL ファイルによる実装 (JsonLinesStorage) を提供する。
/// 将来 SQLite 等への移行時は、この契約を維持したまま実装を差し替える。
/// </para>
/// <para>
/// Phase 1〜2 は追記オンリー。Phase 3-C で履歴編集のため書き換え機能を追加 (ADR-0025)。
/// </para>
/// </remarks>
public interface IStorageService
{
    /// <summary>
    /// エントリを永続化ストレージに追記する。
    /// </summary>
    Task AppendAsync(WorkEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定業務日のエントリを読み込む。
    /// </summary>
    /// <returns>該当業務日のエントリ一覧 (時刻昇順)。存在しない場合は空リスト。</returns>
    Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
        DateOnly businessDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 指定業務日のエントリを全書き換えする (Phase 3-C、履歴編集用)。
    /// </summary>
    /// <param name="businessDate">対象業務日。</param>
    /// <param name="entries">書き込むエントリ一覧 (この内容で既存を完全置換)。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <remarks>
    /// 追記オンリー原則の例外 (ADR-0025)。書き換え前に .bak バックアップを作成。
    /// 全書き換えのため、対象業務日以外のエントリは entries に含めること。
    /// </remarks>
    Task OverwriteByBusinessDateAsync(
        DateOnly businessDate,
        IReadOnlyList<WorkEntry> entries,
        CancellationToken cancellationToken = default);
}