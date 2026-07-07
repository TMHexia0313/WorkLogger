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


    /// <summary>current.json 管理サービス（進行中エントリのスナップショット）。</summary>
    private readonly ICurrentEntryStorage _currentEntryStorage;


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
    public TimeTracker(IStorageService storage, ICurrentEntryStorage currentEntryStorage, Func<DateTimeOffset>? clock = null)
    {
        _storage = storage;
        _currentEntryStorage = currentEntryStorage;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    /// <summary>
    /// 業務を開始する。<see cref="TrackerState.Idle"/> → <see cref="TrackerState.Ready"/>。
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Idle"/> 以外の状態で呼び出された場合。
    /// </exception>
    public async Task StartBusinessAsync(CancellationToken cancellationToken = default)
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

        await SaveCurrentStateAsync(cancellationToken);
    }

    /// <summary>
    /// 作業を開始する。<see cref="TrackerState.Ready"/> → <see cref="TrackerState.Recording"/>。
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TrackerState.Ready"/> 以外の状態で呼び出された場合。
    /// </exception>
    public async Task StartTaskAsync(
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

        await SaveCurrentStateAsync(cancellationToken);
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

        await SaveCurrentStateAsync(cancellationToken);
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

        await _currentEntryStorage.ClearAsync(cancellationToken);
    }

    /// <summary>
    /// 前回起動時のエントリ状態から TimeTracker を復元する（起動時リカバリ用）。
    /// </summary>
    /// <remarks>
    /// <para>
    /// このメソッドは通常の状態遷移メソッドではなく、
    /// 起動時に current.json から読み込んだ状態を反映するための特殊操作。
    /// </para>
    /// <para>
    /// 現在の状態が <see cref="TrackerState.Idle"/> の時のみ呼び出し可能。
    /// 途中で呼ぶと状態機械の整合性が壊れる。
    /// </para>
    /// </remarks>
    /// <param name="businessEntry">復元する業務エントリ。</param>
    /// <param name="workEntry">復元する作業エントリ（作業中でなければ null）。</param>
    /// <exception cref="InvalidOperationException">
    /// 現在の状態が <see cref="TrackerState.Idle"/> でない場合。
    /// </exception>
    public void RestoreState(WorkEntry? businessEntry, WorkEntry? workEntry)
    {
        if (State != TrackerState.Idle)
        {
            throw new InvalidOperationException(
                $"復元は Idle 状態でのみ実行できます。現在の状態: {State}");
        }

        if (businessEntry is null && workEntry is not null)
        {
            throw new InvalidOperationException(
                "作業エントリのみで業務エントリなしの復元は不正な状態です。");
        }

        CurrentBusinessEntry = businessEntry;
        CurrentWorkEntry = workEntry;

        // 状態を決定
        if (businessEntry is null)
        {
            State = TrackerState.Idle;  // 復元するものがない
        }
        else if (workEntry is null)
        {
            State = TrackerState.Ready;  // 業務中、作業なし
        }
        else
        {
            State = TrackerState.Recording;  // 業務中、作業中
        }
    }
    /// <summary>
    /// TimeTracker の状態を強制的に Idle に戻す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 業務日跨ぎ処理で "前日の業務を確定させて Idle に戻す" 用途で使用。
    /// 状態遷移メソッド (StartBusinessAsync 等) と異なり、状態チェックなし。
    /// </para>
    /// <para>
    /// current.json の削除は呼び出し側で行うこと (このメソッドは状態変更のみ)。
    /// </para>
    /// </remarks>
    public void ForceReset()
    {
        CurrentBusinessEntry = null;
        CurrentWorkEntry = null;
        State = TrackerState.Idle;
    }

    /// <summary>
    /// 現在の状態を current.json に保存する（内部ヘルパー）。
    /// </summary>
    /// <remarks>
    /// 各状態遷移メソッドから呼ばれる。
    /// 業務終了時は <see cref="ICurrentEntryStorage.ClearAsync"/> を使うため、このメソッドは使わない。
    /// </remarks>
    private async Task SaveCurrentStateAsync(CancellationToken cancellationToken)
    {
        var state = new CurrentEntryState(
            BusinessEntry: CurrentBusinessEntry,
            WorkEntry: CurrentWorkEntry,
            SavedAt: _clock()
        );
        await _currentEntryStorage.SaveAsync(state, cancellationToken);
    }

}