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