using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests.Services;

public class ExceptionFormatterTests
{
    // ── BuildLogMessage ───────────────────────────

    [Fact]
    public void BuildLogMessage_発生源と型名とメッセージを含む()
    {
        var ex = new InvalidOperationException("何か壊れた");

        var msg = ExceptionFormatter.BuildLogMessage(ex, "UIスレッド");

        Assert.Contains("[UIスレッド]", msg);
        Assert.Contains("InvalidOperationException", msg);
        Assert.Contains("何か壊れた", msg);
    }

    [Fact]
    public void BuildLogMessage_InnerExceptionを矢印で連結する()
    {
        var inner = new FormatException("内側");
        var outer = new InvalidOperationException("外側", inner);

        var msg = ExceptionFormatter.BuildLogMessage(outer, "test");

        Assert.Contains("InvalidOperationException: 外側", msg);
        Assert.Contains("-->", msg);
        Assert.Contains("FormatException: 内側", msg);
    }

    [Fact]
    public void BuildLogMessage_多段のInnerExceptionを全て展開する()
    {
        var lvl3 = new Exception("3層目");
        var lvl2 = new Exception("2層目", lvl3);
        var lvl1 = new Exception("1層目", lvl2);

        var msg = ExceptionFormatter.BuildLogMessage(lvl1, "test");

        Assert.Contains("1層目", msg);
        Assert.Contains("2層目", msg);
        Assert.Contains("3層目", msg);
        // 矢印は2本 (1->2, 2->3)
        Assert.Equal(2, msg.Split("-->").Length - 1);
    }

    [Fact]
    public void BuildLogMessage_InnerExceptionが無ければ矢印は出ない()
    {
        var ex = new Exception("単体");

        var msg = ExceptionFormatter.BuildLogMessage(ex, "test");

        Assert.DoesNotContain("-->", msg);
    }

    [Fact]
    public void BuildLogMessage_nullを渡すと例外()
    {
        Assert.Throws<ArgumentNullException>(
            () => ExceptionFormatter.BuildLogMessage(null!, "test"));
    }

    // ── BuildUserMessage ──────────────────────────

    [Fact]
    public void BuildUserMessage_例外メッセージとログ案内を含む()
    {
        var ex = new InvalidOperationException("接続失敗");

        var msg = ExceptionFormatter.BuildUserMessage(ex);

        Assert.Contains("接続失敗", msg);
        Assert.Contains("app-logs", msg);
    }

    [Fact]
    public void BuildUserMessage_nullを渡すと例外()
    {
        Assert.Throws<ArgumentNullException>(
            () => ExceptionFormatter.BuildUserMessage(null!));
    }
}