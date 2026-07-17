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
        // ログ初期化 (最優先。以降の処理が落ちても記録できるように)
        Services.LoggingSetup.Initialize(AppContext.BaseDirectory);

        // グローバル例外ハンドラ登録 (ADR-0023)
        RegisterGlobalExceptionHandlers();

        Serilog.Log.Information("WorkLogger 起動 (v{Version})",
            System.Reflection.Assembly.GetExecutingAssembly().GetName().Version);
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

    /// <summary>
    /// 3系統の未処理例外ハンドラを登録する (UIスレッド / 非UIスレッド / 未観測Task)。
    /// </summary>
    private void RegisterGlobalExceptionHandlers()
    {
        // #1 UIスレッド: ログして継続 (復帰可能)
        DispatcherUnhandledException += (_, args) =>
        {
            Serilog.Log.Fatal(args.Exception,
                Services.ExceptionFormatter.BuildLogMessage(args.Exception, "UIスレッド"));

            MessageBox.Show(
                Services.ExceptionFormatter.BuildUserMessage(args.Exception),
                "WorkLogger - エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            args.Handled = true; // アプリ継続 (状態は不安定な可能性あり)
            Shutdown(1);
        };

        // #2 非UIスレッド: ログして落ちる (復帰不可)
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                Serilog.Log.Fatal(ex,
                    Services.ExceptionFormatter.BuildLogMessage(ex, "非UIスレッド"));
            }
            else
            {
                Serilog.Log.Fatal("非UIスレッドで非Exception型の未処理例外: {Obj}",
                    args.ExceptionObject);
            }
            Serilog.Log.CloseAndFlush(); // 落ちる前に確実に書き出す
        };

        // #3 未観測Task: ログして観測済みにする (プロセス継続)
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Serilog.Log.Error(args.Exception,
                Services.ExceptionFormatter.BuildLogMessage(args.Exception, "未観測Task"));
            args.SetObserved(); // 観測済みにしてプロセス即死を防ぐ
        };
    }
}