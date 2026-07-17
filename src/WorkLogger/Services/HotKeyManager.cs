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
    /// config のホットキー設定から登録する (Phase 4-C)。
    /// </summary>
    /// <param name="startTaskKey">作業開始キー文字列 (例: "Ctrl+Shift+Alt+S")。</param>
    /// <param name="startTaskEnabled">作業開始ホットキーの有効/無効。</param>
    /// <param name="endTaskKey">作業終了キー文字列。</param>
    /// <param name="endTaskEnabled">作業終了ホットキーの有効/無効。</param>
    /// <param name="showWindowKey">ウィンドウ表示キー文字列。</param>
    /// <param name="showWindowEnabled">ウィンドウ表示ホットキーの有効/無効。</param>
    /// <returns>登録に失敗したホットキーの ID リスト (競合等)。空なら全成功。</returns>
    public List<HotKeyId> RegisterFromConfig(
        string startTaskKey, bool startTaskEnabled,
        string endTaskKey, bool endTaskEnabled,
        string showWindowKey, bool showWindowEnabled)
    {
        var failed = new List<HotKeyId>();

        // 各ホットキーを登録 (有効な場合のみ)
        if (startTaskEnabled && !TryRegister(HotKeyId.StartTask, startTaskKey))
            failed.Add(HotKeyId.StartTask);

        if (endTaskEnabled && !TryRegister(HotKeyId.EndTask, endTaskKey))
            failed.Add(HotKeyId.EndTask);

        if (showWindowEnabled && !TryRegister(HotKeyId.ShowWindow, showWindowKey))
            failed.Add(HotKeyId.ShowWindow);

        return failed;
    }

    /// <summary>
    /// キー文字列をパースして登録を試みる。
    /// </summary>
    private bool TryRegister(HotKeyId id, string keyText)
    {
        if (!TryParseHotKey(keyText, out var modifiers, out var vk))
        {
            return false;  // パース失敗
        }
        return RegisterHotKey(_windowHandle, (int)id, modifiers, vk);
    }

    /// <summary>
    /// "Ctrl+Shift+Alt+S" 形式の文字列を修飾キーと仮想キーコードに変換する。
    /// </summary>
    /// <returns>パース成功なら true。</returns>
    public static bool TryParseHotKey(string keyText, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;

        if (string.IsNullOrWhiteSpace(keyText))
        {
            return false;
        }

        var parts = keyText.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        // 最後の要素がキー、それ以外が修飾キー
        var keyPart = parts[^1];

        foreach (var part in parts[..^1])
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL": modifiers |= MOD_CONTROL; break;
                case "SHIFT": modifiers |= MOD_SHIFT; break;
                case "ALT": modifiers |= MOD_ALT; break;
                default: return false;  // 不明な修飾キー
            }
        }

        // キー部分を仮想キーコードに変換 (A-Z, 0-9)
        if (keyPart.Length == 1)
        {
            char c = char.ToUpperInvariant(keyPart[0]);
            if (c >= 'A' && c <= 'Z')
            {
                vk = (uint)c;  // A=0x41 ... Z=0x5A
                return true;
            }
            if (c >= '0' && c <= '9')
            {
                vk = (uint)c;  // 0=0x30 ... 9=0x39
                return true;
            }
        }

        return false;  // 未対応のキー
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