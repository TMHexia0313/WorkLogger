using WorkLogger.Models.Redmine;

namespace WorkLogger.Models;

/// <summary>
/// プロジェクトマスタの 1 エントリを表す不変オブジェクト。
/// </summary>
/// <param name="Id">プロジェクトの内部ID（例: "juroku-cvo"）。</param>
/// <param name="DisplayName">画面表示用の名称。</param>
/// <param name="RedmineProjectId">Redmine 側のプロジェクト識別子。Phase 6 以降で使用。</param>
/// <param name="Activities">選択可能な作業分類のリスト (Activity オブジェクト、Phase 6.5)。</param>
/// <remarks>
/// <para>
/// ADR-0016 に基づき、Phase 1 では <c>projects.json</c> の手動編集で管理する。
/// アプリ起動時に読み込み、変更反映は再起動を要する。
/// </para>
/// </remarks>
public record ProjectMaster(
    string Id,
    string DisplayName,
    string? RedmineProjectId,
    IReadOnlyList<Activity> Activities,
    bool IsActive = true,
    IReadOnlyList<TicketNode>? Tickets = null
);