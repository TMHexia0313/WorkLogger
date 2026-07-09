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
public record AppConfig(
    string DataDirectory,
    string LogsDirectory, 
    int BusinessDayCutoffHour,
    bool WarnOnBusinessDayCrossover,
    int RecentEntriesDisplayCount
)
{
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
        RecentEntriesDisplayCount: 20
    );
}