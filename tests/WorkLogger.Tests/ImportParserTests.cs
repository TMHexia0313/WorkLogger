using WorkLogger.Models.Import;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests.Services;

public class ImportParserTests
{
    private readonly ImportParser _sut = new();

    // ── 正常系 ───────────────────────────────

    [Fact]
    public void Parse_正常な1行_1レコードを返す()
    {
        var result = _sut.Parse("設計レビュー,2026/07/17 09:00:00 JST,2026/07/17 10:30:00 JST");

        Assert.Single(result.Records);
        Assert.Empty(result.SkippedLines);

        var r = result.Records[0];
        Assert.Equal("設計レビュー", r.Description);
        Assert.Equal(new DateTimeOffset(2026, 7, 17, 9, 0, 0, TimeSpan.FromHours(9)), r.StartTime);
        Assert.Equal(new DateTimeOffset(2026, 7, 17, 10, 30, 0, TimeSpan.FromHours(9)), r.EndTime);
    }

    [Fact]
    public void Parse_パース結果はJSTオフセットを持つ()
    {
        var result = _sut.Parse("作業,2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST");

        Assert.Equal(TimeSpan.FromHours(9), result.Records[0].StartTime.Offset);
        Assert.Equal(TimeSpan.FromHours(9), result.Records[0].EndTime.Offset);
    }

    [Fact]
    public void Parse_複数行_LFとCRLF混在_全部パースできる()
    {
        var text =
            "作業A,2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST\n" +
            "作業B,2026/07/17 10:00:00 JST,2026/07/17 11:00:00 JST\r\n" +
            "作業C,2026/07/17 11:00:00 JST,2026/07/17 12:00:00 JST";

        var result = _sut.Parse(text);

        Assert.Equal(3, result.Records.Count);
        Assert.Empty(result.SkippedLines);
        Assert.Equal(new[] { "作業A", "作業B", "作業C" },
                     result.Records.Select(r => r.Description).ToArray());
    }

    [Theory]
    // iOSショートカットが吐く1桁時・分・秒を許容する (H:m:s)
    [InlineData("作業,2026/07/17 9:5:3 JST,2026/07/17 9:6:4 JST")]
    // 2桁ゼロ埋め (HH:mm:ss)
    [InlineData("作業,2026/07/17 09:05:03 JST,2026/07/17 09:06:04 JST")]
    public void Parse_1桁時刻と2桁時刻の両方を許容する(string line)
    {
        var result = _sut.Parse(line);

        Assert.Single(result.Records);
        Assert.Empty(result.SkippedLines);
    }

    [Fact]
    public void Parse_各列の前後空白はトリムされる()
    {
        var result = _sut.Parse("  作業  , 2026/07/17 09:00:00 JST , 2026/07/17 10:00:00 JST ");

        Assert.Single(result.Records);
        Assert.Equal("作業", result.Records[0].Description);
    }

    // ── 異常系（スキップされる）─────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Parse_空または空白入力_空の結果を返す(string? input)
    {
        var result = _sut.Parse(input!);

        Assert.Empty(result.Records);
        Assert.Empty(result.SkippedLines);
    }

    [Fact]
    public void Parse_空行は結果にもスキップにも含まれない()
    {
        var text =
            "作業A,2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST\n" +
            "\n" +
            "   \n" +
            "作業B,2026/07/17 10:00:00 JST,2026/07/17 11:00:00 JST";

        var result = _sut.Parse(text);

        Assert.Equal(2, result.Records.Count);
        Assert.Empty(result.SkippedLines); // 空行はスキップ扱いにもしない
    }

    [Theory]
    [InlineData("作業,2026/07/17 09:00:00 JST")]                                   // 2列
    [InlineData("作業,2026/07/17 09:00:00 JST,10:00:00 JST,余分")]                  // 4列
    public void Parse_列数が3でない行はスキップされる(string line)
    {
        var result = _sut.Parse(line);

        Assert.Empty(result.Records);
        Assert.Single(result.SkippedLines);
        Assert.Equal(line, result.SkippedLines[0]);
    }

    [Fact]
    public void Parse_作業内容が空の行はスキップされる()
    {
        var result = _sut.Parse(",2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST");

        Assert.Empty(result.Records);
        Assert.Single(result.SkippedLines);
    }

    [Theory]
    [InlineData("作業,不正な日付,2026/07/17 10:00:00 JST")]        // 開始が不正
    [InlineData("作業,2026/07/17 09:00:00 JST,ダメ")]             // 終了が不正
    [InlineData("作業,2026/13/40 09:00:00 JST,2026/07/17 10:00:00 JST")] // 存在しない日付
    public void Parse_日付がパースできない行はスキップされる(string line)
    {
        var result = _sut.Parse(line);

        Assert.Empty(result.Records);
        Assert.Single(result.SkippedLines);
    }

    [Fact]
    public void Parse_正常行と不正行が混在_正常だけ拾い不正は退避する()
    {
        var text =
            "OK1,2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST\n" +
            "列たりない,2026/07/17 09:00:00 JST\n" +
            "OK2,2026/07/17 10:00:00 JST,2026/07/17 11:00:00 JST\n" +
            "日付ダメ,xxx,yyy";

        var result = _sut.Parse(text);

        Assert.Equal(2, result.Records.Count);
        Assert.Equal(2, result.SkippedLines.Count);
        Assert.Contains("列たりない,2026/07/17 09:00:00 JST", result.SkippedLines);
        Assert.Contains("日付ダメ,xxx,yyy", result.SkippedLines);
    }

    // ── 現状仕様の記録（=直すか別途ADRで判断する挙動）──────────

    [Fact]
    public void Parse_開始が終了より後の行はスキップされる()
    {
        // ADR-0035: 時系列の逆転 (start > end) は不正な入力としてスキップする。
        var line = "逆転,2026/07/17 10:00:00 JST,2026/07/17 09:00:00 JST";
        var result = _sut.Parse(line);
        Assert.Empty(result.Records);
        Assert.Single(result.SkippedLines);
        Assert.Equal(line, result.SkippedLines[0]);
    }

    [Fact]
    public void Parse_開始と終了が同一の行は通す()
    {
        // start == end は 0 分作業であり逆転ではない。通す (後段の 0 時間ドロップに委ねる)。
        var result = _sut.Parse("同時刻,2026/07/17 09:00:00 JST,2026/07/17 09:00:00 JST");
        Assert.Single(result.Records);
        Assert.Empty(result.SkippedLines);
    }


    [Fact]
    public void 現状仕様_作業内容にカンマを含むとスキップされる()
    {
        // 🟡 単純な "," split のため、内容中のカンマで列数が狂いスキップされる。
        //    PWA側でカンマ入力が起き得るなら要対処。現状はスキップが仕様。
        var result = _sut.Parse("調査, 設計,2026/07/17 09:00:00 JST,2026/07/17 10:00:00 JST");

        Assert.Empty(result.Records);
        Assert.Single(result.SkippedLines);
    }
}