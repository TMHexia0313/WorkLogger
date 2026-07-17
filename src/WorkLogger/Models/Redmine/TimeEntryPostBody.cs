using System.Text.Json.Serialization;

namespace WorkLogger.Models.Redmine;

/// <summary>
/// time_entries POST の JSON body (Phase 7)。
/// </summary>
/// <remarks>
/// Redmine API 仕様: { "time_entry": { issue_id, hours, ... } }
/// </remarks>
public record TimeEntryPostBody
{
    [JsonPropertyName("time_entry")]
    public required TimeEntryData TimeEntry { get; init; }
}

/// <summary>
/// time_entry の中身 (Phase 7)。
/// </summary>
public record TimeEntryData
{
    [JsonPropertyName("issue_id")]
    public required int IssueId { get; init; }

    [JsonPropertyName("hours")]
    public required double Hours { get; init; }

    [JsonPropertyName("activity_id")]
    public required int ActivityId { get; init; }

    [JsonPropertyName("comments")]
    public string Comments { get; init; } = "";

    [JsonPropertyName("spent_on")]
    public required string SpentOn { get; init; }  // "yyyy-MM-dd"
}