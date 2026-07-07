using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 起動時リカバリロジックを担うサービス。
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ICurrentEntryStorage"/> から読み込んだ状態と、
/// ユーザーの <see cref="RecoveryChoice"/> に応じて、
/// JSONL 追記 or 状態復元 or 破棄を実行する (ADR-0017)。
/// </para>
/// </remarks>
public class RecoveryService
{
    private readonly IStorageService _storage;
    private readonly ICurrentEntryStorage _currentEntryStorage;
    private readonly TimeTracker _tracker;
    private readonly Func<DateTimeOffset> _clock;

    /// <summary>
    /// <see cref="RecoveryService"/> の新しいインスタンスを初期化する。
    /// </summary>
    public RecoveryService(
        IStorageService storage,
        ICurrentEntryStorage currentEntryStorage,
        TimeTracker tracker,
        Func<DateTimeOffset>? clock = null)
    {
        _storage = storage;
        _currentEntryStorage = currentEntryStorage;
        _tracker = tracker;
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    /// <summary>
    /// ユーザーの選択に応じたリカバリ処理を実行する。
    /// </summary>
    /// <param name="state">current.json から読み込んだ状態。</param>
    /// <param name="choice">ユーザーの選択。</param>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    public async Task ExecuteAsync(
        CurrentEntryState state,
        RecoveryChoice choice,
        CancellationToken cancellationToken = default)
    {
        switch (choice)
        {
            case RecoveryChoice.EndAtSavedTime:
                await EndWithTimeAsync(state, state.SavedAt, cancellationToken);
                break;

            case RecoveryChoice.EndAtNow:
                await EndWithTimeAsync(state, _clock(), cancellationToken);
                break;

            case RecoveryChoice.Restore:
                _tracker.RestoreState(state.BusinessEntry, state.WorkEntry);
                // current.json はそのまま残す
                break;

            case RecoveryChoice.Discard:
                await _currentEntryStorage.ClearAsync(cancellationToken);
                // JSONL には追記しない
                break;
        }
    }

    /// <summary>
    /// 未終了エントリを指定時刻で終了扱いにして JSONL に追記する。
    /// </summary>
    private async Task EndWithTimeAsync(
        CurrentEntryState state,
        DateTimeOffset endTime,
        CancellationToken cancellationToken)
    {
        // 作業エントリがあれば先に終了
        if (state.WorkEntry is not null)
        {
            var completedWork = state.WorkEntry with { EndTime = endTime };
            await _storage.AppendAsync(completedWork, cancellationToken);
        }

        // 業務エントリを終了
        if (state.BusinessEntry is not null)
        {
            var completedBusiness = state.BusinessEntry with { EndTime = endTime };
            await _storage.AppendAsync(completedBusiness, cancellationToken);
        }

        // current.json を削除
        await _currentEntryStorage.ClearAsync(cancellationToken);
    }

    /// <summary>
    /// 深夜跨ぎが発生しているか判定する。
    /// </summary>
    public bool IsBusinessDayCrossover(CurrentEntryState state, int cutoffHour)
    {
        if (state.BusinessEntry is null) return false;
        return BusinessDayCalculator.IsBusinessDayCrossover(
            state.BusinessEntry.BusinessDate,
            _clock(),
            cutoffHour);
    }

    /// <summary>
    /// 業務日跨ぎの処理を実行する。
    /// </summary>
    public async Task HandleBusinessDayCrossoverAsync(
        CurrentEntryState state,
        BusinessDayChoice choice,
        CancellationToken cancellationToken = default)
    {
        // 選択肢に応じた EndTime を計算
        DateTimeOffset? endTime = choice switch
        {
            BusinessDayChoice.EndYesterdayAt2359 =>
                new DateTimeOffset(
                    state.BusinessEntry!.BusinessDate.ToDateTime(new TimeOnly(23, 59)),
                    state.BusinessEntry.StartTime.Offset),
            BusinessDayChoice.EndYesterdayAt2200 =>
                new DateTimeOffset(
                    state.BusinessEntry!.BusinessDate.ToDateTime(new TimeOnly(22, 0)),
                    state.BusinessEntry.StartTime.Offset),
            BusinessDayChoice.ContinueAsYesterday => null,
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        };

        if (endTime is null)
        {
            // ContinueAsYesterday: 何もしない (Ready/Recording のまま)
            return;
        }

        // 前日の業務を指定時刻で終了扱い
        if (state.WorkEntry is not null)
        {
            var completedWork = state.WorkEntry with { EndTime = endTime };
            await _storage.AppendAsync(completedWork, cancellationToken);
        }

        var completedBusiness = state.BusinessEntry! with { EndTime = endTime };
        await _storage.AppendAsync(completedBusiness, cancellationToken);

        // TimeTracker を Idle に戻す
        //_tracker.RestoreState(null, null);

        // TimeTracker を Idle に戻す
        _tracker.ForceReset();


        // current.json 削除
        await _currentEntryStorage.ClearAsync(cancellationToken);
    }
}