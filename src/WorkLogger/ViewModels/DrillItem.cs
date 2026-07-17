using WorkLogger.Models.Redmine;

namespace WorkLogger.ViewModels;

/// <summary>
/// ドリルダウンの選択肢 1 つ (Phase 9)。
/// 手動分類とチケットを統一的に扱う。
/// </summary>
public record DrillItem
{
    /// <summary>表示名 (📁 は UI 側で付与)。</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>チケット ID (手動分類は null)。</summary>
    public int? TicketId { get; init; }

    /// <summary>子を持つか (📁 表示 + ドリルダウン継続の判定)。</summary>
    public bool HasChildren { get; init; }

    /// <summary>手動分類か (その他 等)。</summary>
    public bool IsManual { get; init; }

    /// <summary>RedmineIssueId (末端確定時に使用、手動は null)。</summary>
    public string? RedmineIssueId => TicketId?.ToString();

    /// <summary>この項目で確定できるか (末端 or 手動)。</summary>
    public bool IsSelectable => IsManual || !HasChildren;

    /// <summary>UI 表示用の接頭辞 (子ありは 📁)。</summary>
    public string DisplayWithMark =>
        HasChildren ? $"📁 {DisplayName}" : DisplayName;
}