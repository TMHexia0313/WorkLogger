using System.Text.Json.Serialization;

namespace WorkLogger.Models.Redmine;

/// <summary>
/// Redmine API の issues.json レスポンス全体 (Phase 6.5-G)。
/// </summary>
public record RedmineIssuesResponse
{
    [JsonPropertyName("issues")]
    public List<RedmineIssue> Issues { get; init; } = new();

    [JsonPropertyName("total_count")]
    public int TotalCount { get; init; }

    [JsonPropertyName("offset")]
    public int Offset { get; init; }

    [JsonPropertyName("limit")]
    public int Limit { get; init; }
}

/// <summary>
/// Redmine のチケット 1 件 (Phase 6.5-G)。
/// </summary>
public record RedmineIssue
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    [JsonPropertyName("tracker")]
    public RedmineTracker? Tracker { get; init; }

    [JsonPropertyName("parent")]
    public RedmineParent? Parent { get; init; }
}

/// <summary>
/// Redmine のトラッカー (Phase 6.5-G)。
/// </summary>
public record RedmineTracker
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = "";
}

/// <summary>親チケット参照 (Phase 9)。</summary>
public record RedmineParent
{
    [JsonPropertyName("id")]
    public int Id { get; init; }
}

/// <summary>末端(リーフ)チケット + 親名 (Phase 9)。</summary>
public record RedmineLeafIssue(
    int Id,
    string Subject,
    string? ParentName  // 親名。集合外なら "#親ID" 形式
);

/// <summary>
/// チケットの階層ノード (Phase 9、ドリルダウン用)。
/// </summary>
/// <param name="Id">チケット ID。</param>
/// <param name="Subject">チケット件名。</param>
/// <param name="ParentId">親チケット ID (根なら null)。</param>
public record TicketNode(
    int Id,
    string Subject,
    int? ParentId
);