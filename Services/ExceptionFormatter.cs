using System.Text;

namespace WorkLogger.Services;

/// <summary>
/// 未処理例外をログ/表示用に整形する純粋関数群 (v1.3.0, ADR-0023)。
/// </summary>
/// <remarks>
/// UI やロガーに依存しない純粋関数として実装し、単体テスト可能にする。
/// </remarks>
public static class ExceptionFormatter
{
    /// <summary>
    /// 例外をログ出力用の1行サマリに整形する。
    /// </summary>
    /// <param name="ex">対象の例外。</param>
    /// <param name="source">発生源 (例: "UIスレッド", "非UIスレッド", "未観測Task")。</param>
    /// <returns>「[source] 型名: メッセージ (--> InnerException 型名: メッセージ)」形式の文字列。</returns>
    public static string BuildLogMessage(Exception ex, string source)
    {
        ArgumentNullException.ThrowIfNull(ex);

        var sb = new StringBuilder();
        sb.Append('[').Append(source).Append("] ");
        AppendException(sb, ex);

        var inner = ex.InnerException;
        while (inner is not null)
        {
            sb.Append(" --> ");
            AppendException(sb, inner);
            inner = inner.InnerException;
        }

        return sb.ToString();
    }

    /// <summary>
    /// ユーザー向けエラーダイアログに表示する本文を整形する。
    /// </summary>
    /// <param name="ex">対象の例外。</param>
    /// <returns>技術詳細を抑えたユーザー向けメッセージ。</returns>
    public static string BuildUserMessage(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        return
            "予期しないエラーが発生したため、WorkLogger を終了します。\n\n" +
            $"内容: {ex.Message}\n\n" +
            "詳細は app-logs フォルダのログに記録されました。\n" +
            "記録中だった作業内容が保存されていない可能性があります。";
    }

    private static void AppendException(StringBuilder sb, Exception ex)
        => sb.Append(ex.GetType().Name).Append(": ").Append(ex.Message);
}