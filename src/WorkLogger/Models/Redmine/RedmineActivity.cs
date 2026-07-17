using System.Text.Json.Serialization;

namespace WorkLogger.Models.Redmine;

/// <summary>
/// Redmine の作業分類 (time_entry_activities) レスポンス (Phase 7)。
/// </summary>
public record RedmineActivitiesResponse
{
    [JsonPropertyName("time_entry_activities")]
    public List<RedmineActivity> Activities { get; init; } = new();
}

/// <summary>
/// Redmine の作業分類 1 件 (Phase 7)。
/// </summary>
public record RedmineActivity
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = "";
}