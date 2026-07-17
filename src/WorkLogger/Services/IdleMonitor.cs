using System.Windows.Threading;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// 状態滞留を検出して記録し忘れを防ぐサービス (Phase 5)。
/// </summary>
/// <remarks>
/// <para>
/// Win32 のアイドル検出 (GetLastInputInfo) は不要 (Hexia の設計)。
/// 「PC 操作の有無」ではなく「状態が Idle/Ready のまま N 分経過」を検出する。
/// </para>
/// <para>
/// - Idle 滞留: 業務開始し忘れ
/// - Ready 滞留: 作業開始し忘れ
/// - Recording: 検出しない (会議・集中作業 OK)
/// </para>
/// <para>
/// 段階的エスカレーション:
/// - N 分ごとに通知 (繰り返し)
/// - MaxCount 回で確認ダイアログ
/// </para>
/// </remarks>
public class IdleMonitor : IDisposable
{
    private readonly DispatcherTimer _timer;
    private DateTimeOffset _lastStateChangeTime;
    private TrackerState _currentState = TrackerState.Idle;
    private int _notifyCount;
    private bool _paused;  // 確認ダイアログ No 後の一時停止用 (今回は No=終了だが念のため)

    // 設定
    private bool _enabled;
    private int _reminderMinutes;
    private int _maxCount;

    // ─── イベント ───

    /// <summary>状態滞留の通知 (バルーン用)。引数は現在状態。</summary>
    public event Action<TrackerState>? ReminderTriggered;

    /// <summary>N 回超過時の確認ダイアログ要求。引数は現在状態。</summary>
    public event Action<TrackerState>? MaxCountReached;

    // ─── コンストラクタ ───

    public IdleMonitor()
    {
        _timer = new DispatcherTimer
        {
            // 1 分ごとにチェック (分単位の判定なので 1 分粒度で十分)
            Interval = TimeSpan.FromMinutes(1)
        };
        _timer.Tick += OnTimerTick;
    }

    // ─── 設定適用 ───

    /// <summary>config から設定を適用する。</summary>
    public void ApplyConfig(bool enabled, int reminderMinutes, int maxCount)
    {
        _enabled = enabled;
        _reminderMinutes = Math.Max(1, reminderMinutes);  // 最低 1 分
        _maxCount = Math.Max(1, maxCount);                // 最低 1 回

        if (_enabled)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    // ─── 状態変化の通知 (MainWindow から呼ぶ) ───

    /// <summary>
    /// 状態が変化したことを通知する。滞留タイマーをリセット。
    /// </summary>
    public void NotifyStateChanged(TrackerState newState)
    {
        _currentState = newState;
        _lastStateChangeTime = DateTimeOffset.Now;
        _notifyCount = 0;   // カウントリセット
        _paused = false;    // 一時停止解除
    }

    // ─── タイマー処理 ───

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (!_enabled || _paused)
        {
            return;
        }

        // Recording 中は検出しない (会議・集中作業 OK)
        if (_currentState == TrackerState.Recording)
        {
            return;
        }

        // 滞留時間を計算
        var elapsed = DateTimeOffset.Now - _lastStateChangeTime;
        var elapsedMinutes = elapsed.TotalMinutes;

        // 次の通知タイミング (reminderMinutes × (notifyCount + 1))
        var nextThreshold = _reminderMinutes * (_notifyCount + 1);

        if (elapsedMinutes >= nextThreshold)
        {
            _notifyCount++;

            if (_notifyCount >= _maxCount)
            {
                // N 回到達: 確認ダイアログ
                MaxCountReached?.Invoke(_currentState);
                _paused = true;  // ダイアログ表示中は一時停止
            }
            else
            {
                // 通常の通知 (バルーン)
                ReminderTriggered?.Invoke(_currentState);
            }
        }
    }

    // ─── Dispose ───

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        GC.SuppressFinalize(this);
    }
}