using WorkLogger.Models.Backup;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests.Services;

public class BackupPlannerTests
{
    // ── BuildEntries ──────────────────────────────

    [Fact]
    public void BuildEntries_Settingsスコープはconfigとprojectsを含む()
    {
        var entries = BackupPlanner.BuildEntries(BackupScope.Settings);

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Kind == BackupItemKind.Config);
        Assert.Contains(entries, e => e.Kind == BackupItemKind.Projects);
    }

    [Fact]
    public void BuildEntries_Configのみなら1件()
    {
        var entries = BackupPlanner.BuildEntries(BackupScope.Config);

        var e = Assert.Single(entries);
        Assert.Equal(BackupItemKind.Config, e.Kind);
        Assert.Equal("config.json", e.ZipEntryPath);
    }

    [Fact]
    public void BuildEntries_Noneなら空()
    {
        Assert.Empty(BackupPlanner.BuildEntries(BackupScope.None));
    }

    [Fact]
    public void BuildEntries_WorkLogsは固定エントリに含めない()
    {
        // WorkLogs は可変個数のため BuildEntries の対象外 (実ファイル走査は Service 側)
        var entries = BackupPlanner.BuildEntries(BackupScope.WorkLogs);
        Assert.Empty(entries);
    }

    [Fact]
    public void BuildEntries_AllでもBuildEntriesはconfigとprojectsのみ()
    {
        var entries = BackupPlanner.BuildEntries(BackupScope.All);

        Assert.Equal(2, entries.Count); // WorkLogs は含まれない
        Assert.DoesNotContain(entries, e => e.Kind == BackupItemKind.WorkLog);
    }

    // ── Classify ──────────────────────────────────

    [Theory]
    [InlineData("manifest.json", BackupItemKind.Manifest)]
    [InlineData("config.json", BackupItemKind.Config)]
    [InlineData("data/projects.json", BackupItemKind.Projects)]
    [InlineData("data/logs/2026-07-17.jsonl", BackupItemKind.WorkLog)]
    [InlineData("data/logs/subfolder/x.jsonl", BackupItemKind.WorkLog)]
    [InlineData("something/else.txt", BackupItemKind.Unknown)]
    [InlineData("", BackupItemKind.Unknown)]
    public void Classify_エントリパスを正しく分類する(string path, BackupItemKind expected)
    {
        Assert.Equal(expected, BackupPlanner.Classify(path));
    }

    [Fact]
    public void Classify_バックスラッシュ区切りも正規化して分類する()
    {
        Assert.Equal(BackupItemKind.Projects, BackupPlanner.Classify("data\\projects.json"));
        Assert.Equal(BackupItemKind.WorkLog, BackupPlanner.Classify("data\\logs\\a.jsonl"));
    }

    [Fact]
    public void Classify_logsフォルダ自体はWorkLogとしない()
    {
        // 末尾スラッシュ = ディレクトリエントリ → WorkLog ではない
        Assert.Equal(BackupItemKind.Unknown, BackupPlanner.Classify("data/logs/"));
    }

    // ── IsCompatible ──────────────────────────────

    [Theory]
    [InlineData(1, 1, true)]    // 同一
    [InlineData(1, 2, true)]    // 過去バージョンを新アプリで読む
    [InlineData(2, 1, false)]   // 未来バージョンは読めない
    [InlineData(0, 1, false)]   // 不正 (1未満)
    [InlineData(-5, 1, false)]  // 不正
    public void IsCompatible_バージョン互換を判定する(int manifest, int current, bool expected)
    {
        Assert.Equal(expected, BackupPlanner.IsCompatible(manifest, current));
    }

    [Fact]
    public void IsCompatible_既定は現在バージョン基準()
    {
        Assert.True(BackupPlanner.IsCompatible(BackupPlanner.CurrentFormatVersion));
        Assert.False(BackupPlanner.IsCompatible(BackupPlanner.CurrentFormatVersion + 1));
    }

    // ── DetectSource ──────────────────────────────

    [Fact]
    public void DetectSource_zip拡張子はZipと判定()
    {
        var src = BackupPlanner.DetectSource("worklogger-backup-20260717.zip");
        Assert.Equal(ImportSourceKind.Zip, src.Kind);
    }

    [Fact]
    public void DetectSource_大文字ZIPも受理()
    {
        var src = BackupPlanner.DetectSource("BACKUP.ZIP");
        Assert.Equal(ImportSourceKind.Zip, src.Kind);
    }

    [Theory]
    [InlineData("config.json", BackupItemKind.Config)]
    [InlineData("projects.json", BackupItemKind.Projects)]
    public void DetectSource_単体JSONはファイル名で種別判定(string name, BackupItemKind kind)
    {
        var src = BackupPlanner.DetectSource(name);
        Assert.Equal(ImportSourceKind.SingleJson, src.Kind);
        Assert.Equal(kind, src.ItemKind);
    }

    [Fact]
    public void DetectSource_フルパスでもファイル名部分で判定()
    {
        var src = BackupPlanner.DetectSource(@"C:\Users\Hexia\Downloads\config.json");
        Assert.Equal(ImportSourceKind.SingleJson, src.Kind);
        Assert.Equal(BackupItemKind.Config, src.ItemKind);
    }

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("data.csv")]
    [InlineData("")]
    public void DetectSource_非対応ファイルはUnsupported(string name)
    {
        var src = BackupPlanner.DetectSource(name);
        Assert.Equal(ImportSourceKind.Unsupported, src.Kind);
    }

    // ── BuildBackupFileName ───────────────────────

    [Fact]
    public void BuildBackupFileName_タイムスタンプ付きbak名を生成()
    {
        var ts = new DateTimeOffset(2026, 7, 17, 10, 30, 45, TimeSpan.FromHours(9));
        var name = BackupPlanner.BuildBackupFileName("config.json", ts);

        Assert.Equal("config.json.20260717_103045.bak", name);
    }

    [Fact]
    public void BuildBackupFileName_空文字は例外()
    {
        var ts = DateTimeOffset.Now;
        Assert.Throws<ArgumentException>(() => BackupPlanner.BuildBackupFileName("", ts));
    }
}