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

    private static readonly DateOnly SubmissionDay = new(2026, 7, 17);

    private RedmineSubmitViewModel SubmitScreen(IStorageService storage, FakeRedmineClient client)
    {
        client.Activities = [new RedmineActivity { Id = 15, Name = "開発" }];
        var screen = new RedmineSubmitViewModel(
            new FakeCredentialStore(new RedmineCredential("dummy")),
            new TimeEntryAggregator(storage, Projects), storage,
            new FakeRedmineClientFactory(client), 15, "https://example.invalid/")
        {
            FromDate = SubmissionDay.ToDateTime(TimeOnly.MinValue),
            ToDate = SubmissionDay.ToDateTime(TimeOnly.MinValue)
        };
        screen.RequestConfirmSubmit += _ => true;
        return screen;
    }

    [Fact]
    public async Task 送信予定を保存できない場合はPOSTしない()
    {
        var storage = new ControlledStorage(Logs) { FailOverwrite = true };
        var work = Work(SubmissionDay, false);
        await storage.AppendAsync(work, TestContext.Current.CancellationToken);
        var client = new FakeRedmineClient();
        var screen = SubmitScreen(storage, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Single(screen.Items);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(client.PostedSubmissions);
        Assert.Equal(work, Assert.Single(await Logs.ReadByBusinessDateAsync(SubmissionDay, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task 登録済みで保存失敗なら再起動後に手動照合して同期を確定できる()
    {
        var ct = TestContext.Current.CancellationToken;
        var storage = new ControlledStorage(Logs);
        await storage.AppendAsync(Work(SubmissionDay, false), ct);
        var client = new FakeRedmineClient
        {
            PostBehavior = _ =>
            {
                storage.FailOverwrite = true;
                return (true, "登録済み");
            }
        };
        var screen = SubmitScreen(storage, client);
        string? warning = null;
        screen.RequestShowError += (_, message) => warning = message;
        await screen.AggregateCommand.ExecuteAsync(null);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Contains("Redmine 登録済み", warning);
        Assert.Contains("保存に失敗", warning);

        var reopened = SubmitScreen(Logs, client);
        await reopened.AggregateCommand.ExecuteAsync(null);
        Assert.Empty(reopened.Items);
        Assert.Single(reopened.Pending);
        await reopened.ResolveCommand.ExecuteAsync("registered");
        Assert.Empty(reopened.Pending);
        Assert.Single(client.PostedSubmissions);
        var saved = Assert.Single(await Logs.ReadByBusinessDateAsync(SubmissionDay, ct));
        Assert.True(saved.SyncedToRedmine);
        Assert.Null(saved.PendingSubmission);
    }

    [Fact]
    public async Task タイムアウト後は再起動しても要確認で未登録の明示確認まで再送できない()
    {
        var ct = TestContext.Current.CancellationToken;
        await Logs.AppendAsync(Work(SubmissionDay, false), ct);
        await Logs.AppendAsync(Work(SubmissionDay, false), ct);
        var client = new FakeRedmineClient { PostBehavior = _ => throw new TaskCanceledException() };
        var screen = SubmitScreen(Logs, client);
        string? warning = null;
        screen.RequestShowError += (_, message) => warning = message;
        await screen.AggregateCommand.ExecuteAsync(null);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Contains("登録結果不明", warning);

        var reopened = SubmitScreen(Logs, client);
        await reopened.AggregateCommand.ExecuteAsync(null);
        Assert.Empty(reopened.Items);
        var pending = Assert.Single(reopened.Pending);
        Assert.Equal(2, pending.Hours);
        Assert.Equal("123", pending.IssueId);
        Assert.Equal(15, pending.ActivityId);
        Assert.Equal("設計; 設計", pending.Comments);
        await reopened.SubmitCommand.ExecuteAsync(null);
        await reopened.ResolveCommand.ExecuteAsync("unregistered");
        Assert.Single(client.PostedSubmissions);
        Assert.Empty(reopened.Pending);
        Assert.Equal(2, Assert.Single(reopened.Items).SourceEntryIds.Count);
    }

    [Fact]
    public async Task バッチの一部成功と結果不明を除き登録拒否分だけ再試行できる()
    {
        var ct = TestContext.Current.CancellationToken;
        foreach (var issue in new[] { "1", "2", "3" })
            await Logs.AppendAsync(Work(SubmissionDay, false) with { RedmineIssueId = issue }, ct);
        var client = new FakeRedmineClient
        {
            PostBehavior = entry => entry.IssueId switch
            {
                "1" => (false, "HTTP 422"),
                "2" => throw new TimeoutException(),
                _ => (true, "成功")
            }
        };
        var screen = SubmitScreen(Logs, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Equal("1", Assert.Single(screen.Items).IssueId);
        Assert.Equal("2", Assert.Single(screen.Pending).IssueId);
        var saved = await Logs.ReadByBusinessDateAsync(SubmissionDay, ct);
        Assert.True(saved.Single(e => e.RedmineIssueId == "3").SyncedToRedmine);

        client.PostBehavior = _ => (true, "成功");
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "1", "2", "3", "1" }, client.PostedSubmissions.Select(s => s.IssueId));
        Assert.Empty(screen.Items);
        Assert.Equal(2, (await Logs.ReadByBusinessDateAsync(SubmissionDay, ct)).Count(e => e.SyncedToRedmine));
    }

    [Fact]
    public async Task 送信処理中の再集計と二重実行を拒否する()
    {
        var storage = new ControlledStorage(Logs);
        var work = Work(SubmissionDay, false);
        await storage.AppendAsync(work, TestContext.Current.CancellationToken);
        var client = new FakeRedmineClient();
        var screen = SubmitScreen(storage, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        storage.DelayedDay = SubmissionDay;
        storage.Snapshot = [work];
        var sending = screen.SubmitCommand.ExecuteAsync(null);
        Assert.False(screen.AggregateCommand.CanExecute(null));
        Assert.False(screen.SubmitCommand.CanExecute(null));
        await screen.SubmitCommand.ExecuteAsync(null);
        await screen.AggregateCommand.ExecuteAsync(null);
        storage.DelayedDay = null;
        storage.Release.SetResult(true);
        await sending;
        Assert.Single(client.PostedSubmissions);
        Assert.Empty(screen.Items);
    }

    [Fact]
    public async Task 保存中の日付変更は無視して元の業務日に保存する()
    {
        var ct = TestContext.Current.CancellationToken;
        var storage = new ControlledStorage(Logs);
        var edit = new HistoryEditViewModel(storage, []);
        var date = edit.SelectedDate;
        var day = DateOnly.FromDateTime(date);
        await edit.LoadEntriesAsync();
        edit.AddCommand.Execute(null);
        storage.DelayedDay = day;
        var saving = edit.SaveCommand.ExecuteAsync(null);
        Assert.True(edit.IsSaving);
        edit.SelectedDate = date.AddDays(-1);
        storage.Release.SetResult(true);
        await saving;
        Assert.Equal(date, edit.SelectedDate);
        Assert.Single(await Logs.ReadByBusinessDateAsync(day, ct));
    }

    [Fact]
    public async Task 集計後に元の時間が編集された場合は古い工数を送信しない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var work = Work(SubmissionDay, false);
        await logs.AppendAsync(work, ct);
        var client = new FakeRedmineClient();
        var screen = SubmitScreen(logs, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Equal(1, Assert.Single(screen.Items).Hours);
        var edited = work with { EndTime = work.StartTime.AddHours(2) };
        await logs.OverwriteByBusinessDateAsync(SubmissionDay, [edited], ct);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(client.PostedSubmissions);
        Assert.Equal(2, Assert.Single(screen.Items).Hours);
    }

    [Fact]
    public async Task 期間外の要確認は月をまたいで送信試行単位で数える()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        foreach (var day in new[] { SubmissionDay.AddMonths(-2), SubmissionDay, SubmissionDay.AddDays(1) })
        {
            var pending = new PendingSubmission(Guid.NewGuid(), day, "123", 2, 15, "設計", DateTimeOffset.Now);
            await logs.AppendAsync(Work(day, false) with { PendingSubmission = pending }, ct);
            await logs.AppendAsync(Work(day, false) with { PendingSubmission = pending }, ct);
        }

        var aggregator = new TimeEntryAggregator(logs, Projects);
        Assert.Equal(2, await aggregator.CountPendingOutsideAsync(SubmissionDay, SubmissionDay, ct));
        var screen = SubmitScreen(logs, new FakeRedmineClient());
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Contains("期間外に要確認が 2 件", screen.OutsidePendingNotice);
        Assert.Single(screen.Pending);
        Assert.Empty(screen.Items);
    }

    [Fact]
    public async Task 期間を広げると要確認一覧に現れ明示的な未登録確認まで再送対象にならない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var day = SubmissionDay.AddMonths(-1);
        var pending = new PendingSubmission(Guid.NewGuid(), day, "123", 1, 15, "設計", DateTimeOffset.Now);
        await logs.AppendAsync(Work(day, false) with { PendingSubmission = pending }, ct);
        var client = new FakeRedmineClient();
        var screen = SubmitScreen(logs, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Empty(screen.Items);
        Assert.Empty(screen.Pending);
        Assert.Contains("期間外に要確認が 1 件", screen.OutsidePendingNotice);

        screen.FromDate = day.ToDateTime(TimeOnly.MinValue);
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Empty(screen.OutsidePendingNotice);
        Assert.Empty(screen.Items);
        Assert.Equal(pending.AttemptId, Assert.Single(screen.Pending).AttemptId);
        await screen.ResolveCommand.ExecuteAsync("unregistered");
        Assert.Empty(screen.Pending);
        Assert.Single(screen.Items);
        Assert.Empty(client.PostedSubmissions);
    }

    [Fact]
    public async Task 送信後の変更を警告確認して保存した場合だけ通常の送信に戻せる()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var original = Work(SubmissionDay, true) with { EditedAfterSync = true };
        await logs.AppendAsync(original, ct);
        var edit = new HistoryEditViewModel(logs, []);
        if (DateOnly.FromDateTime(edit.SelectedDate) == SubmissionDay)
            await edit.LoadEntriesAsync();
        else
        {
            edit.SelectedDate = SubmissionDay.ToDateTime(TimeOnly.MinValue);
            await edit.CurrentLoad;
        }
        var entry = Assert.Single(edit.Entries);
        Assert.True(edit.ReturnToUnsentCommand.CanExecute(null));

        var accept = false;
        string? warning = null;
        edit.RequestConfirmReturnToUnsent += message => { warning = message; return accept; };
        edit.ReturnToUnsentCommand.Execute(null);
        Assert.Contains("Redmine", warning);
        Assert.Contains("二重登録", warning);
        Assert.Equal(original, entry.ToModel());

        accept = true;
        edit.ReturnToUnsentCommand.Execute(null);
        Assert.False(edit.ReturnToUnsentCommand.CanExecute(null));
        Assert.False(entry.ToModel().EditedAfterSync);
        Assert.DoesNotContain("変更済み", entry.SyncNotice);
        Assert.Equal(original, Assert.Single(await logs.ReadByBusinessDateAsync(SubmissionDay, ct)));
        await edit.SaveCommand.ExecuteAsync(null);
        var saved = Assert.Single(await logs.ReadByBusinessDateAsync(SubmissionDay, ct));
        Assert.Equal(original with { SyncedToRedmine = false, EditedAfterSync = false }, saved);

        var client = new FakeRedmineClient();
        var screen = SubmitScreen(logs, client);
        await screen.AggregateCommand.ExecuteAsync(null);
        Assert.Equal(original.Id, Assert.Single(Assert.Single(screen.Items).SourceEntryIds));
        Assert.Empty(client.PostedSubmissions);
        await screen.SubmitCommand.ExecuteAsync(null);
        Assert.Single(client.PostedSubmissions);
        Assert.True(Assert.Single(await logs.ReadByBusinessDateAsync(SubmissionDay, ct)).SyncedToRedmine);
    }

    [Fact]
    public async Task 要確認と未変更の送信済み行は履歴画面から未送信に戻せない()
    {
        var ct = TestContext.Current.CancellationToken;
        var logs = Logs;
        var edit = new HistoryEditViewModel(logs, []);
        var day = DateOnly.FromDateTime(edit.SelectedDate);
        var pending = Work(day, false) with
        {
            EditedAfterSync = true,
            PendingSubmission = new PendingSubmission(Guid.NewGuid(), day, "123", 1, 15, "設計", DateTimeOffset.Now)
        };
        await logs.AppendAsync(pending, ct);
        await logs.AppendAsync(Work(day, true), ct);
        await edit.LoadEntriesAsync();
        Assert.Equal(2, edit.Entries.Count);
        edit.RequestConfirmReturnToUnsent += _ => throw new InvalidOperationException();
        foreach (var entry in edit.Entries)
        {
            edit.SelectedEntry = entry;
            Assert.False(edit.ReturnToUnsentCommand.CanExecute(null));
            edit.ReturnToUnsentCommand.Execute(null);
        }
        await edit.SaveCommand.ExecuteAsync(null);
        Assert.Empty(await new TimeEntryAggregator(logs, Projects).AggregateAsync(day, day, 15, ct));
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
