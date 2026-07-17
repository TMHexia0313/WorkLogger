using WorkLogger.Models.Redmine;

namespace WorkLogger.Services;

/// <summary>
/// TicketNode のフラットリストから階層を辿るヘルパー (Phase 9)。
/// </summary>
/// <remarks>
/// ドリルダウン UI 用。根・子の取得、末端判定を提供。
/// フラット + ParentId 構造 (ADR 準拠) を階層として扱う。
/// </remarks>
public class TicketHierarchy
{
    private readonly IReadOnlyList<TicketNode> _all;
    private readonly HashSet<int> _parentIds;  // 誰かの親になっている ID

    public TicketHierarchy(IReadOnlyList<TicketNode> tickets)
    {
        _all = tickets ?? Array.Empty<TicketNode>();
        // 親 ID 集合を事前計算 (末端判定用)
        _parentIds = _all
            .Where(t => t.ParentId is not null)
            .Select(t => t.ParentId!.Value)
            .ToHashSet();
    }

    /// <summary>
    /// 根チケット (このプロジェクト内で親を持たない、or 親が集合外) を取得。
    /// </summary>
    public IReadOnlyList<TicketNode> GetRoots()
    {
        var allIds = _all.Select(t => t.Id).ToHashSet();
        // 親がいない、または親が取得集合の外 (別トラッカー等) = 根扱い
        return _all
            .Where(t => t.ParentId is null || !allIds.Contains(t.ParentId.Value))
            .ToList();
    }

    /// <summary>
    /// 指定チケットの直接の子を取得。
    /// </summary>
    public IReadOnlyList<TicketNode> GetChildren(int parentId)
    {
        return _all.Where(t => t.ParentId == parentId).ToList();
    }

    /// <summary>
    /// 指定チケットが子を持つか (末端でないか)。
    /// </summary>
    public bool HasChildren(int id)
    {
        return _parentIds.Contains(id);
    }
}