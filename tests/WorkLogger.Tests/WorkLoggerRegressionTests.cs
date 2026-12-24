// WorkLogger bb3d2ae 用。tests/WorkLogger.Tests/ に置いて実行する。
// 修正後に守りたい動作を記述しているため、レビュー時点のコードでは3件とも失敗する。
// 実際の Redmine や利用者のデータは使わない。各テスト専用の一時ディレクトリを使用する。
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WorkLogger.Models;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using WorkLogger.ViewModels;
using Xunit;

namespace WorkLogger.Tests;

public sealed class WorkLoggerRegressionTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("worklogger-review-");
    private JsonLinesStorage Logs => new(Path.Combine(_root.FullName, "logs"));
    private ProjectRepository Projects => new(
        Path.Combine(_root.FullName, "conf"), Path.Combine(_root.FullName, "legacy"));

    public void Dispose() => _root.Delete(recursive: true);

    private static WorkEntry Work(DateOnly day, bool synced)
    {
        var start = new DateTimeOffset(day.ToDateTime(new TimeOnly(9, 0)), TimeSpan.FromHours(9));
        return new WorkEntry(Guid.NewGuid(), EntryType.Work, day, start, start.AddHours(1),
            "設計", "proj", "開発", "123", synced, false, null);
    }

    [Fact]
    public async Task 履歴を変更せず保存しても送信済みの作業は再集計されない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, Array.Empty<ProjectMaster>());
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var work = Work(day, synced: true);
        await logs.AppendAsync(work, ct);
        var aggregator = new TimeEntryAggregator(logs, Projects);
        Assert.Empty(await aggregator.AggregateAsync(day, day, 15, ct));

        await edit.LoadEntriesAsync();
        Assert.Single(edit.Entries);
        await edit.SaveCommand.ExecuteAsync(null);

        Assert.Equal(work.Id, Assert.Single(await logs.ReadByBusinessDateAsync(day, ct)).Id);
        Assert.Empty(await aggregator.AggregateAsync(day, day, 15, ct));
    }

    [Fact]
    public async Task 日付変更の読み込み中は別の日の内容で上書きできない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var slow = new ControlledStorage(logs);
        var edit = new HistoryEditViewModel(slow, Array.Empty<ProjectMaster>());
        var dayA = DateOnly.FromDateTime(edit.SelectedDate);
        var dayB = dayA.AddDays(-1);
        var originalB = Work(dayB, synced: false);
        await logs.AppendAsync(Work(dayA, synced: false), ct);
        await logs.AppendAsync(originalB, ct);
        await edit.LoadEntriesAsync();
        Assert.Single(edit.Entries);

        // B の読み込み完了だけを遅らせ、A がまだ表示されている間に保存を試す。
        slow.DelayedDay = dayB;
        slow.Snapshot = await logs.ReadByBusinessDateAsync(dayB, ct);
        try
        {
            edit.SelectedDate = dayB.ToDateTime(TimeOnly.MinValue);
            if (edit.SaveCommand.CanExecute(null))
                await edit.SaveCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
        finally
        {
            slow.Release.TrySetResult(true);
        }

        Assert.Equal(originalB, Assert.Single(await logs.ReadByBusinessDateAsync(dayB, ct)));
    }

    [Fact]
    public async Task POST成功後に同期保存が失敗しても同じ工数を通常の再送候補に戻さない()
    {
        var day = new DateOnly(2026, 7, 17);
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var work = Work(day, synced: false);
        await logs.AppendAsync(work, ct);
        var storage = new ControlledStorage(logs);
        var aggregator = new TimeEntryAggregator(storage, Projects);
        var client = new FakeRedmineClient
        {
            Activities = new List<RedmineActivity> { new() { Id = 15, Name = "開発" } },
            PostBehavior = _ =>
            {
                // POST の応答を受け取った後のローカル更新に限定して障害を発生させる。
                storage.FailOverwrite = true;
                return (true, "送信成功");
            }
        };
        var vm = new RedmineSubmitViewModel(
            new FakeCredentialStore(new RedmineCredential("dummy")),
            aggregator, storage, new FakeRedmineClientFactory(client), 15, "https://example.invalid/")
        {
            FromDate = day.ToDateTime(TimeOnly.MinValue),
            ToDate = day.ToDateTime(TimeOnly.MinValue)
        };
        vm.RequestConfirmSubmit += _ => true;
        await vm.AggregateCommand.ExecuteAsync(null);
        Assert.Single(vm.Items);

        // 現行実装は IOException が伝播する。例外の有無と再送判定を分けて確認する。
        var error = await Record.ExceptionAsync(() => vm.SubmitCommand.ExecuteAsync(null));
        var sent = Assert.Single(client.PostedSubmissions);
        Assert.Equal(work.Id, Assert.Single(sent.SourceEntryIds));
        storage.FailOverwrite = false;
        Assert.Empty(await aggregator.AggregateAsync(day, day, 15, ct));
        Assert.Null(error);
    }

    private sealed class ControlledStorage(IStorageService inner) : IStorageService
    {
        public DateOnly? DelayedDay { get; set; }
        public IReadOnlyList<WorkEntry> Snapshot { get; set; } = Array.Empty<WorkEntry>();
        public bool FailOverwrite { get; set; }
        public TaskCompletionSource<bool> Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task AppendAsync(WorkEntry entry, CancellationToken ct = default)
            => inner.AppendAsync(entry, ct);

        public async Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
            DateOnly day, CancellationToken ct = default)
        {
            if (day != DelayedDay) return await inner.ReadByBusinessDateAsync(day, ct);
            await Release.Task.WaitAsync(ct);
            return Snapshot;
        }

        public Task OverwriteByBusinessDateAsync(
            DateOnly day, IReadOnlyList<WorkEntry> entries, CancellationToken ct = default)
            => FailOverwrite
                ? Task.FromException(new IOException("テスト用の同期保存エラー"))
                : inner.OverwriteByBusinessDateAsync(day, entries, ct);
    }
}
