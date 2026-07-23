namespace WorkLogger.Models;

/// <summary>
/// アプリケーション全体の設定を表す不変オブジェクト。
/// </summary>
/// <param name="DataDirectory">
/// データ保存先ディレクトリ。相対パスの場合は exe のあるフォルダを基準とする。
/// デフォルト: <c>./data</c> (ADR-0004)
/// </param>
/// <param name="LogsDirectory">
/// ログ (稼働データ) の保存先ディレクトリ。設定画面で変更可能。
/// デフォルト: <c>./data/logs</c> (ADR-0023)
/// </param>
/// <param name="BusinessDayCutoffHour">
/// 業務日の切り替わり時刻 (時、0-23)。この時刻を境に業務日を判定する。
/// デフォルト: <c>5</c> (ADR-0008)
/// </param>
/// <param name="WarnOnBusinessDayCrossover">
/// 業務日跨ぎ検出時に警告を表示するか。
/// デフォルト: <c>true</c>
/// </param>
/// <param name="RecentEntriesDisplayCount">
/// メイン画面に表示する最近のエントリ件数。
/// デフォルト: <c>20</c>
/// </param>
/// <param name="HotKeyStartTask">作業開始のグローバルホットキー。デフォルト Ctrl+Shift+Alt+S (ADR-0026)。</param>
/// <param name="HotKeyEndTask">作業終了のグローバルホットキー。デフォルト Ctrl+Shift+Alt+E。</param>
/// <param name="HotKeyShowWindow">ウィンドウ表示のグローバルホットキー。デフォルト Ctrl+Shift+Alt+W。</param>
/// <param name="HotKeyStartTaskEnabled">作業開始ホットキーの有効/無効。</param>
/// <param name="HotKeyEndTaskEnabled">作業終了ホットキーの有効/無効。</param>
/// <param name="HotKeyShowWindowEnabled">ウィンドウ表示ホットキーの有効/無効。</param>
/// <param name="IdleReminderEnabled">アイドルリマインダー (記録し忘れ通知) の有効/無効。</param>
/// <param name="IdleReminderMinutes">通知間隔 (分)。この時間ごとに状態滞留を通知。</param>
/// <param name="IdleReminderMaxCount">この回数通知しても状態が変わらなければ確認ダイアログを表示。</param>
/// <param name="RedmineDefaultActivityId">
/// time_entries 送信時のデフォルト作業分類 ID。
/// デフォルト: 15 (事務作業)。送信画面で行ごとに変更可能 (Phase 7)。
/// </param>
public record AppConfig(
    string DataDirectory,
    string LogsDirectory, 
    int BusinessDayCutoffHour,
    bool WarnOnBusinessDayCrossover,
    int RecentEntriesDisplayCount,
    string HotKeyStartTask = "Ctrl+Shift+Alt+S", 
    string HotKeyEndTask = "Ctrl+Shift+Alt+E", 
    string HotKeyShowWindow = "Ctrl+Shift+Alt+W", 
    bool HotKeyStartTaskEnabled = true, 
    bool HotKeyEndTaskEnabled = true, 
    bool HotKeyShowWindowEnabled = true ,
    bool IdleReminderEnabled = true,
    int IdleReminderMinutes = 10, 
    int IdleReminderMaxCount = 5 ,
    int RedmineDefaultActivityId = 15,
    string? RedmineUrl = null,
    int SchemaVersion = 0 // ← 追加。旧configは欠如=0になる (ADR-0041)
)
{
    /// <summary>現行の config スキーマ番号 (ADR-0041)。</summary>
    public const int CurrentSchema = 2;
    /// <summary>
    /// 全項目デフォルト値の <see cref="AppConfig"/> を返す。
    /// </summary>
    /// <remarks>
    /// <c>config.json</c> が存在しない初回起動時等に使用する。
    /// </remarks>
    public static AppConfig CreateDefault() => new(
        DataDirectory: "./data",
        LogsDirectory: "./data/logs", // ← ★追加（後方互換）
        BusinessDayCutoffHour: 5,
        WarnOnBusinessDayCrossover: true,
        RecentEntriesDisplayCount: 20,
        HotKeyStartTask: "Ctrl+Shift+Alt+S",
        HotKeyEndTask: "Ctrl+Shift+Alt+E",
        HotKeyShowWindow: "Ctrl+Shift+Alt+W",
        HotKeyStartTaskEnabled: true,
        HotKeyEndTaskEnabled: true,
        HotKeyShowWindowEnabled: true,
        IdleReminderEnabled: true,
        IdleReminderMinutes: 10,
        IdleReminderMaxCount: 5,
        RedmineDefaultActivityId: 15,
        RedmineUrl: null,
        SchemaVersion: CurrentSchema
    );
}