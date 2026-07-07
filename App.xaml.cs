using System.Threading;
using System.Windows;

namespace WorkLogger;

/// <summary>
/// アプリケーションのエントリポイント。
/// </summary>
/// <remarks>
/// <para>
/// Mutex による 2 重起動禁止を実装。
/// 既にプロセスが起動している場合、メッセージ表示して即終了する。
/// </para>
/// </remarks>
public partial class App : Application
{
    /// <summary>
    /// アプリケーション識別用の Mutex 名。
    /// Global プレフィックスにより Terminal Services セッション間でも共有される。
    /// </summary>
    private const string MutexName = "Global\\WorkLogger_SingleInstance_Mutex";

    /// <summary>2 重起動防止用の Mutex。</summary>
    private static Mutex? _mutex;

    /// <summary>Mutex を所有しているか (OnExit で ReleaseMutex 呼び分け用)。</summary>
    private bool _mutexOwned;

    /// <summary>
    /// アプリケーション起動時のフック。
    /// Mutex を取得し、既に起動中なら終了する。
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        _mutexOwned = createdNew;

        if (!createdNew)
        {
            // 既に他のプロセスが起動中
            MessageBox.Show(
                "WorkLogger は既に起動しています。\n\n" +
                "タスクバーで既存のウィンドウを確認してください。",
                "WorkLogger",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            // Mutex を破棄せず終了 (既存プロセスが所有中のため)
            _mutex.Dispose();
            _mutex = null;

            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    /// <summary>
    /// アプリケーション終了時のフック。
    /// Mutex を解放する。
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        if (_mutex is not null)
        {
            if (_mutexOwned)
            {
                _mutex.ReleaseMutex();
            }
            _mutex.Dispose();
            _mutex = null;
        }

        base.OnExit(e);
    }
}