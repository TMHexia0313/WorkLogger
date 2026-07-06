namespace WorkLogger;

/// <summary>
/// 履歴リスト表示用の一時的な DTO (Phase 1 コードビハインド版)。
/// </summary>
/// <remarks>
/// Phase 2 で MVVM 化する際に廃止予定。
/// ViewModel + IValueConverter に置き換える。
/// </remarks>
public class HistoryDisplayItem
{
    /// <summary>時刻範囲表示（例: "09:00-10:30"）。</summary>
    public string TimeRange { get; set; } = "";

    /// <summary>継続時間表示（例: "(1.5h)"）。</summary>
    public string Duration { get; set; } = "";

    /// <summary>作業内容。</summary>
    public string Description { get; set; } = "";

    /// <summary>プロジェクトと作業分類の表示（例: "[社内業務] / [会議]"）。</summary>
    public string ProjectAndActivity { get; set; } = "";
}