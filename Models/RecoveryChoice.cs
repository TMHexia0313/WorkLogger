namespace WorkLogger.Models;

/// <summary>
/// リカバリダイアログでのユーザーの選択。
/// </summary>
public enum RecoveryChoice
{
    /// <summary>最終保存時刻 (savedAt) で終了扱いにする (推奨)。</summary>
    EndAtSavedTime,

    /// <summary>現在時刻で終了扱いにする。</summary>
    EndAtNow,

    /// <summary>そのまま復元して続行する。</summary>
    Restore,

    /// <summary>記録を破棄する。</summary>
    Discard
}