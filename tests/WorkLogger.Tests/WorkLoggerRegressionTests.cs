// WorkLogger bb3d2ae 用。tests/WorkLogger.Tests/ に置いて実行する。
// 修正後に守りたい動作を記述しているため、レビュー時点のコードでは3件とも失敗する。
// 実際の Redmine や利用者のデータは使わない。各テスト専用の一時ディレクトリを使用する。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    [Fact]
    public async Task 混在日の保存で日跨ぎと秒と背景フラグを保持し新規分だけ未送信で追加する()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var work = Work(day, true);
        var start = work.StartTime.AddHours(14).AddSeconds(23);
        var synced = work with { StartTime = start, EndTime = start.AddHours(2), IsBackground = true };
        var unsent = Work(day, false);
        var marker = Work(day, false) with { Type = EntryType.BusinessStart };
        foreach (var entry in new[] { synced, unsent, marker }) await logs.AppendAsync(entry, ct);

        await edit.LoadEntriesAsync();
        edit.AddCommand.Execute(null);
        await edit.SaveCommand.ExecuteAsync(null);

        var saved = await logs.ReadByBusinessDateAsync(day, ct);
        Assert.Contains(synced, saved);
        Assert.Contains(unsent, saved);
        Assert.Contains(marker, saved);
        Assert.False(Assert.Single(saved.Except([synced, unsent, marker])).SyncedToRedmine);
    }

    [Fact]
    public async Task 送信済みの変更はローカルに限定し再集計しない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        await logs.AppendAsync(Work(day, true), ct);
        await edit.LoadEntriesAsync();
        Assert.Single(edit.Entries).Description = "変更後";
        await edit.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(await logs.ReadByBusinessDateAsync(day, ct));
        Assert.Equal("変更後", saved.Description);
        Assert.True(saved.SyncedToRedmine);
        Assert.True(saved.EditedAfterSync);
        await edit.LoadEntriesAsync();
        Assert.Contains("Redmine", Assert.Single(edit.Entries).SyncNotice);
        Assert.Empty(await new TimeEntryAggregator(logs, Projects).AggregateAsync(day, day, 15, ct));
    }

    [Fact]
    public async Task 別日混入を拒否し送信済みの全削除は確認後に対象日だけ反映する()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var other = Work(day.AddDays(day.Day == 1 ? 1 : -1), false);
        var synced = Work(day, true);
        await logs.AppendAsync(synced, ct);
        await logs.AppendAsync(other, ct);
        await Assert.ThrowsAsync<ArgumentException>(() => logs.OverwriteByBusinessDateAsync(day, [other], ct));
        await edit.LoadEntriesAsync();
        string? warning = null;
        edit.RequestConfirmDelete += message => { warning = message; return true; };
        edit.DeleteCommand.Execute(null);
        Assert.Contains("Redmine", warning);
        await edit.SaveCommand.ExecuteAsync(null);
        Assert.Empty(await logs.ReadByBusinessDateAsync(day, ct));
        Assert.Equal(other, Assert.Single(await logs.ReadByBusinessDateAsync(other.BusinessDate, ct)));
    }

    [Fact]
    public async Task 連続変更で先に開始した読み込みが最後に完了しても最新日を表示する()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var storage = new ControlledStorage(logs);
        var edit = new HistoryEditViewModel(storage, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var latest = Work(day.AddDays(-2), false);
        await logs.AppendAsync(latest, ct);
        storage.DelayedDay = day.AddDays(-1);
        edit.SelectedDate = edit.SelectedDate.AddDays(-1);
        var stale = edit.CurrentLoad;
        edit.SelectedDate = edit.SelectedDate.AddDays(-1);
        await edit.CurrentLoad;
        storage.Release.SetResult(true);
        await stale;
        Assert.Equal(latest, Assert.Single(edit.Entries).ToModel());
        Assert.True(edit.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task 初期読み込み中と読み込み失敗後は直接実行でも保存できない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var storage = new ControlledStorage(logs);
        var edit = new HistoryEditViewModel(storage, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var original = Work(day, false);
        await logs.AppendAsync(original, ct);
        storage.DelayedDay = day;
        var load = edit.LoadEntriesAsync();
        Assert.False(edit.SaveCommand.CanExecute(null));
        await edit.SaveCommand.ExecuteAsync(null);
        storage.Release.SetResult(true);
        await load;
        Assert.True(edit.SaveCommand.CanExecute(null));
        storage.FailedDay = day;
        await edit.LoadEntriesAsync();
        Assert.False(edit.SaveCommand.CanExecute(null));
        storage.FailedDay = null;
        await edit.SaveCommand.ExecuteAsync(null);
        Assert.Equal(original, Assert.Single(await logs.ReadByBusinessDateAsync(day, ct)));
    }

    [Fact]
    public async Task 読み込み後の追記があれば古い画面から上書きしない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        await edit.LoadEntriesAsync();
        var added = Work(day, false);
        await logs.AppendAsync(added, ct);
        await edit.SaveCommand.ExecuteAsync(null);
        Assert.Equal(added, Assert.Single(await logs.ReadByBusinessDateAsync(day, ct)));
    }

    private sealed class ControlledStorage(IStorageService inner) : IStorageService
    {
        public DateOnly? DelayedDay { get; set; }
        public IReadOnlyList<WorkEntry> Snapshot { get; set; } = Array.Empty<WorkEntry>();
        public DateOnly? FailedDay { get; set; }
        public bool FailOverwrite { get; set; }
        public TaskCompletionSource<bool> Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task AppendAsync(WorkEntry entry, CancellationToken ct = default)
            => inner.AppendAsync(entry, ct);

        public async Task<IReadOnlyList<WorkEntry>> ReadByBusinessDateAsync(
            DateOnly day, CancellationToken ct = default)
        {
            if (day == FailedDay) throw new IOException("読み込み失敗");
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
