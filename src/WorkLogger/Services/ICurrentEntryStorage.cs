using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// current.json (進行中エントリのスナップショット) の読み書きを担う契約。
/// </summary>
/// <remarks>
/// アトミック書き込みパターン (temp → rename + bak バックアップ) で
/// 破損耐性を提供する (ADR-0012)。
/// </remarks>
public interface ICurrentEntryStorage
{
    /// <summary>
    /// 現在の状態を current.json に保存する。
    /// </summary>
    /// <param name="state">保存する状態。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    Task SaveAsync(CurrentEntryState state, CancellationToken cancellationToken = default);

    /// <summary>
    /// 保存されている状態を読み込む。
    /// </summary>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>
    /// 保存された状態。ファイル未存在時は null。
    /// current.json が壊れている場合は current.json.bak からの復旧を試みる。
    /// </returns>
    Task<CurrentEntryState?> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 保存ファイルを削除する（正常な業務終了時に呼ぶ想定）。
    /// </summary>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    Task ClearAsync(CancellationToken cancellationToken = default);
}