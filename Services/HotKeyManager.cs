using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace WorkLogger.Services;

/// <summary>
/// グローバルホットキーを管理するサービス (Phase 4-B)。
/// </summary>
/// <remarks>
/// <para>
/// Win32 API (user32.dll) の RegisterHotKey を P/Invoke で呼び、
/// 他アプリ使用中でも効くグローバルホットキーを実現する。
/// </para>
/// <para>
/// P/Invoke は PowerShell の Add-Type と同じ発想 (C# から Win32 API 呼び出し)。
/// </para>
/// </remarks>
public class HotKeyManager : IDisposable
{
    // ─── Win32 API (P/Invoke) ───

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // ─── 修飾キー定数 ───

    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;

    /// <summary>Ctrl+Shift+Alt の組み合わせ (3 修飾、競合稀)。</summary>
    private const uint MOD_CTRL_SHIFT_ALT = MOD_CONTROL | MOD_SHIFT | MOD_ALT;

    /// <summary>WM_HOTKEY メッセージ。</summary>
    private const int WM_HOTKEY = 0x0312;

    // ─── ホットキー ID (enum、予測 2) ───

    /// <summary>ホットキーの識別子。</summary>
    public enum HotKeyId
    {
        StartTask = 1,
        EndTask = 2,
        ShowWindow = 3
    }

    // ─── フィールド ───

    private readonly IntPtr _windowHandle;
    private HwndSource? _source;
    private bool _disposed;

    /// <summary>ホットキーが押された時に発火するイベント。</summary>
    public event Action<HotKeyId>? HotKeyPressed;

    // ─── コンストラクタ ───

    /// <summary>
    /// <see cref="HotKeyManager"/> を初期化する。
    /// </summary>
    /// <param name="windowHandle">ウィンドウハンドル (Loaded 後に取得)。</param>
    public HotKeyManager(IntPtr windowHandle)
    {
        _windowHandle = windowHandle;

        // メッセージフックを設定
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(WndProc);
    }

    // ─── ホットキー登録 ───

    /// <summary>
    /// デフォルトのホットキー (Ctrl+Shift+Alt+S/E/W) を登録する。
    /// </summary>
    /// <returns>全て登録成功なら true。</returns>
    public bool RegisterDefaults()
    {
        // 仮想キーコード: S=0x53, E=0x45, W=0x57
        bool ok = true;
        ok &= RegisterHotKey(_windowHandle, (int)HotKeyId.StartTask, MOD_CTRL_SHIFT_ALT, 0x53); // S
        ok &= RegisterHotKey(_windowHandle, (int)HotKeyId.EndTask, MOD_CTRL_SHIFT_ALT, 0x45);   // E
        ok &= RegisterHotKey(_windowHandle, (int)HotKeyId.ShowWindow, MOD_CTRL_SHIFT_ALT, 0x57); // W
        return ok;
    }

    // ─── メッセージフック ───

    /// <summary>
    /// Win32 メッセージを処理する。WM_HOTKEY を検出してイベント発火。
    /// </summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (Enum.IsDefined(typeof(HotKeyId), id))
            {
                HotKeyPressed?.Invoke((HotKeyId)id);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    // ─── Dispose (終了時 Unregister、予測 3 の A) ───

    public void Dispose()
    {
        if (_disposed) return;

        // 全ホットキー解除
        UnregisterHotKey(_windowHandle, (int)HotKeyId.StartTask);
        UnregisterHotKey(_windowHandle, (int)HotKeyId.EndTask);
        UnregisterHotKey(_windowHandle, (int)HotKeyId.ShowWindow);

        // フック解除
        _source?.RemoveHook(WndProc);
        _source = null;

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}