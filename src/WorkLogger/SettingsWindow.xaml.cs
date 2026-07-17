using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// 設定ウィンドウ (Phase 3-A)。
/// </summary>
/// <remarks>
/// config.json の設定項目を GUI で編集。MVVM 構成。
/// View 固有の関心事 (OpenFolderDialog, MessageBox) をイベント経由で担当。
/// </remarks>
public partial class SettingsWindow : Window
{
    public SettingsViewModel ViewModel { get; }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // イベント購読
        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestSelectFolder += HandleRequestSelectFolder;
        viewModel.RequestConfirmMigration += HandleRequestConfirmMigration;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;

        Loaded += async (s, e) =>
        {
            // 保存済み Redmine 接続情報を読み込む (ADR-0040: コンストラクタから移設)
            await ViewModel.LoadRedmineCredentialAsync();

            // 読み込み後、API キーを PasswordBox に反映
            // (PasswordBox は Binding 非対応のためコードビハインドで橋渡し)
            if (!string.IsNullOrEmpty(ViewModel.RedmineApiKey))
            {
                redmineApiKeyBox.Password = ViewModel.RedmineApiKey;
            }
        };
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    /// <summary>
    /// フォルダ選択ダイアログ (OpenFolderDialog、.NET 8+)。
    /// </summary>
    private string? HandleRequestSelectFolder(string initialPath)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "ログの保存先フォルダを選択",
            InitialDirectory = System.IO.Directory.Exists(initialPath)
                ? initialPath
                : System.IO.Directory.GetCurrentDirectory()
        };

        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    /// <summary>
    /// データコピーの確認 (Yes/No)。
    /// </summary>
    private bool HandleRequestConfirmMigration(string message)
    {
        var result = MessageBox.Show(
            message, "データコピーの確認",
            MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.Yes);
        return result == MessageBoxResult.Yes;
    }

    private void HandleRequestShowInfo(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void HandleRequestShowError(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>
    /// 数値入力 TextBox で数字以外の入力をブロックする (Phase 3-A)。
    /// </summary>
    /// <remarks>
    /// PreviewTextInput は "これから入力される文字" を検査し、
    /// e.Handled = true でブロックできる。
    /// これにより不正な文字が TextBox に入らず、int Binding の例外を防ぐ。
    /// (空文字は Backspace で作れるが、CanSave で弾く)
    /// </remarks>
    private void NumericTextBox_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        // 入力される文字が全て数字かチェック
        e.Handled = !e.Text.All(char.IsDigit);
    }

    /// <summary>
    /// ホットキー TextBox でキーをキャプチャする (Phase 4-C)。
    /// </summary>
    /// <remarks>
    /// PreviewKeyDown で押されたキーを検出し、"Ctrl+Shift+Alt+S" 形式で
    /// 対応する ViewModel プロパティに設定する。
    /// Tag でどのホットキーかを識別。
    /// </remarks>
    private void HotKeyBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;  // 通常のキー入力を抑制

        // System キー (Alt 絡み) は SystemKey を見る
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;

        // 修飾キー単体は無視 (Ctrl だけ押した等)
        if (key is System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl
            or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift
            or System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
            or System.Windows.Input.Key.System)
        {
            return;
        }

        // A-Z, 0-9 のみ受け付ける
        bool isValidKey =
            (key >= System.Windows.Input.Key.A && key <= System.Windows.Input.Key.Z) ||
            (key >= System.Windows.Input.Key.D0 && key <= System.Windows.Input.Key.D9);

        if (!isValidKey)
        {
            return;  // 未対応キー
        }

        // 修飾キー文字列を構築
        var modifiers = System.Windows.Input.Keyboard.Modifiers;
        var parts = new System.Collections.Generic.List<string>();
        if (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Alt)) parts.Add("Alt");

        // 修飾キーが 1 つもない場合は無効 (グローバルホットキーには修飾必須)
        if (parts.Count == 0)
        {
            return;
        }

        // キー名 (A-Z は D0-D9 でなくそのまま、数字は D0→0)
        string keyName = key.ToString();
        if (keyName.StartsWith("D") && keyName.Length == 2 && char.IsDigit(keyName[1]))
        {
            keyName = keyName[1].ToString();  // D5 → 5
        }
        parts.Add(keyName);

        var hotKeyText = string.Join("+", parts);

        // Tag でどのホットキーか識別し、ViewModel を更新
        if (sender is System.Windows.Controls.TextBox tb && tb.Tag is string tag)
        {
            switch (tag)
            {
                case "StartTask": ViewModel.HotKeyStartTask = hotKeyText; break;
                case "EndTask": ViewModel.HotKeyEndTask = hotKeyText; break;
                case "ShowWindow": ViewModel.HotKeyShowWindow = hotKeyText; break;
            }
        }
    }

    /// <summary>
    /// API キー PasswordBox の変更を ViewModel に反映 (Phase 6-C)。
    /// </summary>
    /// <remarks>
    /// PasswordBox は Binding 非対応 (セキュリティ) のため、
    /// コードビハインドで ViewModel に橋渡し。
    /// </remarks>
    private void RedmineApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.PasswordBox box)
        {
            ViewModel.RedmineApiKey = box.Password;
        }
    }
}