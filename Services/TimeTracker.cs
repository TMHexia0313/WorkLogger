using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 業務・作業の状態機械を管理するサービス。
/// </summary>
/// <remarks>
/// <para>
/// 3 状態 (<see cref="TrackerState.Idle"/> / <see cref="TrackerState.Ready"/> / <see cref="TrackerState.Recording"/>)
/// の状態遷移と、進行中エントリの保持を担う。
/// </para>
/// <para>
/// 永続化は <see cref="IStorageService"/> に委譲する (関心の分離)。
/// </para>
/// <para>
/// Phase 1 では S4 スコープとして「状態遷移 + 永続化呼び出し」までを実装する。
/// current.json のアトミック書き込みは別途 S4b または S9 で対応予定。
/// </para>
/// </remarks>
public class TimeTracker
{
    /// <summary>永続化サービス（依存性注入）。</summary>
    private readonly IStorageService _storage;

    /// <summary>現在の業務日を決定するためのクロック関数（テスト容易性のため）。</summary>
    private readonly Func<DateTimeOffset> _clock;

    /// <summary>現在の状態。</summary>
    public TrackerState State { get; private set; } = TrackerState.Idle;

    /// <summary>進行中の業務エントリ (BusinessStart)。Idle 状態の場合は null。</summary>
    public WorkEntry? CurrentBusinessEntry { get; private set; }

    /// <summary>進行中の作業エントリ (Work)。Recording 状態以外は null。</summary>
    public WorkEntry? CurrentWorkEntry { get; private set; }

    /// <summary>
    /// <see cref="TimeTracker"/> の新しいインスタンスを初期化する。
    /// </summary>
    public TimeTracker(IStorageService storage, Func<DateTimeOffset>? clock = null)
    {
        _storage = storage;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    /// <summary>
    /// 業務を開始する。<see cref="TrackerState.Idle"/> → <see cref="TrackerState.Ready"/>。
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Idle"/> 以外の状態で呼び出された場合。
    /// </exception>
    public Task StartBusinessAsync(CancellationToken cancellationToken = default)
    {
        // 前提条件チェック
        if (State != TrackerState.Idle)
        {
            throw new InvalidOperationException(
                $"業務を開始できません。現在の状態: {State} (要求: Idle)");
        }

        // 現在時刻を取得
        var now = _clock();
        var businessDate = DateOnly.FromDateTime(now.DateTime);

        // BusinessStart エントリを作成（EndTime は業務終了時に確定）
        var businessEntry = new WorkEntry(
            Id: Guid.NewGuid(),
            Type: EntryType.BusinessStart,
            BusinessDate: businessDate,
            StartTime: now,
            EndTime: null,
            Description: null,
            ProjectId: null,
            ActivityCategory: null,
            RedmineIssueId: null,
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: null
        );

        // 自身の状態を更新（永続化は業務終了時にまとめて実施）
        CurrentBusinessEntry = businessEntry;
        State = TrackerState.Ready;

        return Task.CompletedTask;
    }

    /// <summary>
    /// 作業を開始する。<see cref="TrackerState.Ready"/> → <see cref="TrackerState.Recording"/>。
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Ready"/> 以外の状態で呼び出された場合。
    /// </exception>
    public Task StartTaskAsync(
        string description,
        string projectId,
        string activityCategory,
        string? redmineIssueId = null,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        // 前提条件チェック
        if (State != TrackerState.Ready)
        {
            throw new InvalidOperationException(
                $"作業を開始できません。現在の状態: {State} (要求: Ready)");
        }

        // 現在時刻を取得（業務日は CurrentBusinessEntry から引き継ぐ）
        var now = _clock();
        var businessDate = CurrentBusinessEntry!.BusinessDate;

        // Work エントリを作成
        var workEntry = new WorkEntry(
            Id: Guid.NewGuid(),
            Type: EntryType.Work,
            BusinessDate: businessDate,
            StartTime: now,
            EndTime: null,
            Description: description,
            ProjectId: projectId,
            ActivityCategory: activityCategory,
            RedmineIssueId: redmineIssueId,
            SyncedToRedmine: false,
            IsBackground: false,
            Notes: notes
        );

        // 状態更新
        CurrentWorkEntry = workEntry;
        State = TrackerState.Recording;

        return Task.CompletedTask;
    }

    /// <summary>
    /// 現在の作業を終了する。<see cref="TrackerState.Recording"/> → <see cref="TrackerState.Ready"/>。
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Recording"/> 以外の状態で呼び出された場合。
    /// </exception>
    public async Task EndTaskAsync(CancellationToken cancellationToken = default)
    {
        // 前提条件チェック
        if (State != TrackerState.Recording)
        {
            throw new InvalidOperationException(
                $"作業を終了できません。現在の状態: {State} (要求: Recording)");
        }

        // EndTime を確定した Work エントリを作成 (record の with 式)
        var now = _clock();
        var completedEntry = CurrentWorkEntry! with { EndTime = now };

        // 永続化 (JSONL に追記)
        await _storage.AppendAsync(completedEntry, cancellationToken);

        // 状態更新
        CurrentWorkEntry = null;
        State = TrackerState.Ready;
    }

    /// <summary>
    /// 業務を終了する。<see cref="TrackerState.Ready"/> または <see cref="TrackerState.Recording"/> → <see cref="TrackerState.Idle"/>。
    /// </summary>
    /// <remarks>
    /// <see cref="TrackerState.Recording"/> から呼び出された場合、EndTask を連鎖実行してから EndBusiness する (ADR-0021)。
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Idle"/> 状態で呼び出された場合。
    /// </exception>
    public async Task EndBusinessAsync(CancellationToken cancellationToken = default)
    {
        // 前提条件チェック
        if (State == TrackerState.Idle)
        {
            throw new InvalidOperationException(
                $"業務を終了できません。現在の状態: {State} (Ready または Recording が必要)");
        }

        // Recording 状態なら先に作業を終了する (ADR-0021)
        if (State == TrackerState.Recording)
        {
            await EndTaskAsync(cancellationToken);
        }

        // EndTime を確定した BusinessStart エントリを作成
        var now = _clock();
        var completedBusinessEntry = CurrentBusinessEntry! with { EndTime = now };

        // 永続化
        await _storage.AppendAsync(completedBusinessEntry, cancellationToken);

        // 状態更新
        CurrentBusinessEntry = null;
        State = TrackerState.Idle;
    }
}