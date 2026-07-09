using WorkLogger.Models;

namespace WorkLogger.ViewModels;

/// <summary>
/// 履歴 1 件の表示用 ViewModel (Phase 2.3-8)。
/// </summary>
/// <remarks>
/// <para>
/// HistoryDisplayItem (string の詰め合わせ) を廃止し、
/// WorkEntry + プロジェクト名解決を内包した表示モデルに置き換え。
/// </para>
/// <para>
/// IValueConverter を使わず ViewModel で表示変換する設計 (C 案):
/// - Converter は外部データ (projects) 参照が苦手
/// - projects 解決済みの表示名を受け取り、計算プロパティで表示文字列を生成
/// - 変換ロジックが表示モデル自身に集約 (単一責任)
/// </para>
/// </remarks>
public class HistoryItemViewModel
{
    private readonly WorkEntry _entry;
    private readonly string _projectDisplayName;

    /// <summary>
    /// <see cref="HistoryItemViewModel"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="entry">元の Work エントリ。</param>
    /// <param name="projectDisplayName">解決済みのプロジェクト表示名。</param>
    public HistoryItemViewModel(WorkEntry entry, string projectDisplayName)
    {
        _entry = entry;
        _projectDisplayName = projectDisplayName;
    }

    /// <summary>時刻範囲 "HH:mm-HH:mm"。</summary>
    public string TimeRange =>
        _entry.EndTime is { } end
            ? $"{_entry.StartTime:HH:mm}-{end:HH:mm}"
            : $"{_entry.StartTime:HH:mm}-";

    /// <summary>作業時間 "(X.Xh)"。</summary>
    public string Duration =>
        _entry.Duration is { } d ? $"({d.TotalHours:F1}h)" : "(不明)";

    /// <summary>作業内容。</summary>
    public string Description => _entry.Description ?? "(内容なし)";

    /// <summary>プロジェクト / 作業分類 "[名前] / [分類]"。</summary>
    public string ProjectAndActivity =>
        $"[{_projectDisplayName}] / [{_entry.ActivityCategory ?? "(不明)"}]";
}