using System.Text.Json.Serialization;

namespace WorkLogger.Models.Redmine;

/// <summary>
/// Redmine API の projects.json レスポンス全体 (Phase 6)。
/// </summary>
/// <remarks>
/// GET /projects.json のレスポンスをデシリアライズする DTO。
/// ページング対応 (total_count, offset, limit)。
/// </remarks>
public record RedmineProjectsResponse
{
    [JsonPropertyName("projects")]
    public List<RedmineProject> Projects { get; init; } = new();

    [JsonPropertyName("total_count")]
    public int TotalCount { get; init; }

    [JsonPropertyName("offset")]
    public int Offset { get; init; }

    [JsonPropertyName("limit")]
    public int Limit { get; init; }
}

/// <summary>
/// Redmine のプロジェクト 1 件 (Phase 6)。
/// </summary>
public record RedmineProject
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("identifier")]
    public string Identifier { get; init; } = "";

    [JsonPropertyName("description")]
    public string? Description { get; init; }
}