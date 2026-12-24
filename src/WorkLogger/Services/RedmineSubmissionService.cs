using WorkLogger.Models;
using WorkLogger.Models.Redmine;

namespace WorkLogger.Services;

/// <summary>日次・チケット単位で送信予定を記録し、結果が確定した場合だけ解除する。</summary>
public sealed class RedmineSubmissionService(IStorageService storage)
{
    // 別の画面から送信中の予定を「未登録」に戻す操作も防ぐ。
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<string?> SubmitAsync(IRedmineClient client, TimeEntrySubmission submission)
    {
        await Gate.WaitAsync();
        try
        {
            return await SubmitOneAsync(client, submission);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<string?> SubmitOneAsync(IRedmineClient client, TimeEntrySubmission submission)
    {
        var day = submission.SpentOn;
        var pending = new PendingSubmission(Guid.NewGuid(), day, submission.IssueId,
            submission.Hours, submission.ActivityId, submission.Comments, DateTimeOffset.Now);
        try
        {
            var entries = await storage.ReadByBusinessDateAsync(day);
            var ids = submission.SourceEntryIds.ToHashSet();
            var sources = entries.Where(e => ids.Contains(e.Id)).ToList();
            if (ids.Count == 0 || ids.Count != submission.SourceEntryIds.Count ||
                sources.Count != ids.Count || !ids.SetEquals(sources.Select(e => e.Id)) ||
                TimeEntryAggregator.TotalHours(sources) != submission.Hours ||
                TimeEntryAggregator.Comments(sources) != submission.Comments ||
                sources.Any(e => e.SyncedToRedmine || e.PendingSubmission != null ||
                    e.Type != EntryType.Work || e.EndTime == null || e.RedmineIssueId != submission.IssueId))
                return "履歴または送信状態が変更されました。再集計してください。";

            var prepared = entries.Select(e => ids.Contains(e.Id)
                ? e with { PendingSubmission = pending } : e).ToList();
            await storage.OverwriteIfUnchangedAsync(day, entries, prepared);
        }
        catch (Exception ex)
        {
            return $"送信予定の保存に失敗したため送信を中止しました。{ex.Message}";
        }

        bool success;
        string message;
        try
        {
            (success, message) = await client.PostTimeEntryAsync(submission);
        }
        catch (Exception ex)
        {
            return $"登録結果不明 ({ex.GetType().Name})。Redmine で登録の有無を確認してください。";
        }

        try
        {
            await CompleteAsync(pending, success);
            return success ? null : message;
        }
        catch (Exception ex)
        {
            var result = success ? "Redmine 登録済み" : $"登録失敗 ({message})";
            return $"{result}。同期状態の保存に失敗しました。要確認一覧で照合してください。{ex.Message}";
        }
    }

    public async Task ResolveAsync(PendingSubmission pending, bool registered)
    {
        await Gate.WaitAsync();
        try
        {
            await CompleteAsync(pending, registered);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task CompleteAsync(PendingSubmission pending, bool registered)
    {
        var entries = await storage.ReadByBusinessDateAsync(pending.SpentOn);
        if (!entries.Any(e => e.PendingSubmission?.AttemptId == pending.AttemptId))
            throw new InvalidOperationException("対象が見つかりません。再集計してください。");

        var updated = entries.Select(e => e.PendingSubmission?.AttemptId == pending.AttemptId
            ? e with
            {
                PendingSubmission = null,
                SyncedToRedmine = registered,
                EditedAfterSync = registered && e.EditedAfterSync
            }
            : e).ToList();
        await storage.OverwriteIfUnchangedAsync(pending.SpentOn, entries, updated);
    }
}
