using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// プロジェクトマスタへのアクセスを提供するリポジトリの契約。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 では <c>projects.json</c> の手動編集で管理する (ADR-0016)。
/// 本サービスは読み込み専用機能のみを提供する。書き込み/編集は Phase 3 以降で対応。
/// </para>
/// </remarks>
public interface IProjectRepository
{
    /// <summary>
    /// 全プロジェクトマスタを読み込む。
    /// </summary>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>プロジェクトマスタの一覧。ファイル未存在時はデフォルトマスタが返る。</returns>
    /// <exception cref="System.Text.Json.JsonException">
    /// プロジェクトマスタファイルのパースに失敗した場合。
    /// </exception>
    Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// 全プロジェクトマスタを保存する (Phase 3-B)。
    /// </summary>
    /// <param name="projects">保存するプロジェクトマスタの一覧。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    Task SaveAsync(IReadOnlyList<ProjectMaster> projects, CancellationToken cancellationToken = default);
}