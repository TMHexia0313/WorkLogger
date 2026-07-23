using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// SettingsWindow の ViewModel (Phase 3-A)。
/// </summary>
/// <remarks>
/// <para>
/// config.json の設定項目を GUI で編集する。
/// LogsDirectory 変更時はデータコピー (LogsMigrationService、ADR-0023)。
/// </para>
/// <para>
/// 設定/データ/状態の 3 分類:
/// - 設定 (config/projects): exe 同居、変更少
/// - データ (logs): 設定画面で場所変更可 ← このクラスで扱う
/// - 状態 (current): 常に変動、data 配下で割り切り
/// </para>
/// </remarks>
public partial class SettingsViewModel : ObservableObject
{
    private readonly AppConfigLoader _configLoader;
    private readonly LogsMigrationService _migrationService;
    private readonly AppConfig _originalConfig;
    private readonly IRedmineCredentialStore _redmineStore;
    private readonly IRedmineClientFactory _clientFactory;

    // ─── 設定項目 (Binding) ───

    /// <summary>ログ (データ) の保存先。</summary>
    [ObservableProperty]
    private string _logsDirectory;

    /// <summary>業務日の境界時刻 (0-23)。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private int _businessDayCutoffHour;

    /// <summary>業務日跨ぎ警告の有効/無効。</summary>
    [ObservableProperty]
    private bool _warnOnBusinessDayCrossover;

    /// <summary>履歴表示件数。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private int _recentEntriesDisplayCount;

    // ─── ホットキー設定 (Phase 4-C) ───

    [ObservableProperty] private string _hotKeyStartTask;
    [ObservableProperty] private bool _hotKeyStartTaskEnabled;

    [ObservableProperty] private string _hotKeyEndTask;
    [ObservableProperty] private bool _hotKeyEndTaskEnabled;

    [ObservableProperty] private string _hotKeyShowWindow;
    [ObservableProperty] private bool _hotKeyShowWindowEnabled;

    // ─── アイドルリマインダー設定 (Phase 5) ───

    [ObservableProperty] private bool _idleReminderEnabled;
    [ObservableProperty] private int _idleReminderMinutes;
    [ObservableProperty] private int _idleReminderMaxCount;

    // ─── Redmine 接続設定 (Phase 6-C) ───

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestRedmineConnectionCommand))]
    private string _redmineBaseUrl = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestRedmineConnectionCommand))]
    private string _redmineApiKey = "";

    /// <summary>接続テスト結果メッセージ。</summary>
    [ObservableProperty]
    private string _redmineTestResult = "";


    // ─── バリデーション ───

    /// <summary>cutoffHour が有効範囲 (0-23) か。</summary>
    public bool IsCutoffHourValid =>
        BusinessDayCutoffHour >= 0 && BusinessDayCutoffHour <= 23;

    /// <summary>表示件数が有効 (1 以上) か。</summary>
    public bool IsDisplayCountValid =>
        RecentEntriesDisplayCount >= 1;

    // ─── View への通知イベント ───

    /// <summary>ダイアログを閉じる要求 (true=保存完了, false=キャンセル)。</summary>
    public event Action<bool>? RequestClose;

    /// <summary>フォルダ選択を View に要求。引数は初期パス、戻り値は選択パス (キャンセルなら null)。</summary>
    public event Func<string, string?>? RequestSelectFolder;

    /// <summary>データコピーの確認を View に要求。引数はメッセージ、戻り値は "はい" なら true。</summary>
    public event Func<string, bool>? RequestConfirmMigration;

    /// <summary>情報表示を View に要求 (タイトル, メッセージ)。</summary>
    public event Action<string, string>? RequestShowInfo;

    /// <summary>エラー表示を View に要求 (タイトル, メッセージ)。</summary>
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public SettingsViewModel(
    AppConfig currentConfig,
    AppConfigLoader configLoader,
    LogsMigrationService migrationService,
    IRedmineCredentialStore redmineStore, 
    IRedmineClientFactory clientFactory)
    {
        _originalConfig = currentConfig;
        _configLoader = configLoader;
        _migrationService = migrationService;
        _redmineStore = redmineStore;

        _logsDirectory = currentConfig.LogsDirectory;
        _businessDayCutoffHour = currentConfig.BusinessDayCutoffHour;
        _warnOnBusinessDayCrossover = currentConfig.WarnOnBusinessDayCrossover;
        _recentEntriesDisplayCount = currentConfig.RecentEntriesDisplayCount;
        _hotKeyStartTask = currentConfig.HotKeyStartTask;
        _hotKeyStartTaskEnabled = currentConfig.HotKeyStartTaskEnabled;
        _hotKeyEndTask = currentConfig.HotKeyEndTask;
        _hotKeyEndTaskEnabled = currentConfig.HotKeyEndTaskEnabled;
        _hotKeyShowWindow = currentConfig.HotKeyShowWindow;
        _hotKeyShowWindowEnabled = currentConfig.HotKeyShowWindowEnabled;
        _idleReminderEnabled = currentConfig.IdleReminderEnabled;
        _idleReminderMinutes = currentConfig.IdleReminderMinutes;
        _idleReminderMaxCount = currentConfig.IdleReminderMaxCount;
        // ※ LoadRedmineCredential() はコンストラクタから呼ばない (副作用排除、テスタビリティ)
        _clientFactory = clientFactory;
    }

    public async Task LoadRedmineCredentialAsync()
    {
        // URL は config から (ADR-0042)。無ければ社内デフォルトを表示。
        RedmineBaseUrl = string.IsNullOrWhiteSpace(_originalConfig.RedmineUrl)
            ? "https://redmine.example.com/"
            : _originalConfig.RedmineUrl;

        var cred = await _redmineStore.LoadAsync();
        RedmineApiKey = cred?.ApiKey ?? "";
    }

    // ─── コマンド ───

    /// <summary>フォルダ選択ボタン。View に OpenFolderDialog を依頼。</summary>
    [RelayCommand]
    private void SelectFolder()
    {
        var selected = RequestSelectFolder?.Invoke(LogsDirectory);
        if (!string.IsNullOrEmpty(selected))
        {
            LogsDirectory = selected;
        }
    }

    /// <summary>保存ボタン。config 保存 + 必要ならデータコピー。</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        // バリデーション再確認
        if (!IsCutoffHourValid || !IsDisplayCountValid)
        {
            RequestShowError?.Invoke("入力エラー", "設定値が不正です。");
            return;
        }

        // LogsDirectory が変更されたか
        var logsChanged = !string.Equals(
            LogsDirectory, _originalConfig.LogsDirectory,
            StringComparison.OrdinalIgnoreCase);

        // LogsDirectory 変更時、データコピーの確認
        if (logsChanged)
        {
            var confirmed = RequestConfirmMigration?.Invoke(
                $"ログの保存先を変更します。\n\n" +
                $"変更前: {_originalConfig.LogsDirectory}\n" +
                $"変更後: {LogsDirectory}\n\n" +
                $"既存のデータを新しい場所にコピーしますか?\n" +
                $"(元のデータは削除されず残ります)") ?? false;

            if (confirmed)
            {
                var result = await _migrationService.MigrateAsync(
                    _originalConfig.LogsDirectory,
                    LogsDirectory,
                    overwrite: false);

                if (!result.Success)
                {
                    RequestShowError?.Invoke(
                        "データコピー失敗",
                        $"データのコピーに失敗しました。\n\n{result.ErrorMessage}\n\n" +
                        $"設定は保存されません。");
                    return;
                }

                RequestShowInfo?.Invoke(
                    "データコピー完了",
                    $"{result.CopiedFileCount} 件コピーしました。" +
                    (result.SkippedFileCount > 0
                        ? $"\n{result.SkippedFileCount} 件は既存のためスキップしました。"
                        : ""));
            }
        }

        // config.json 保存
        // config.json 保存（_originalConfig を土台に差分だけ上書き）
        try
        {
            var newConfig = _originalConfig with
            {
                LogsDirectory = LogsDirectory,
                BusinessDayCutoffHour = BusinessDayCutoffHour,
                WarnOnBusinessDayCrossover = WarnOnBusinessDayCrossover,
                RecentEntriesDisplayCount = RecentEntriesDisplayCount,
                HotKeyStartTask = HotKeyStartTask,
                HotKeyStartTaskEnabled = HotKeyStartTaskEnabled,
                HotKeyEndTask = HotKeyEndTask,
                HotKeyEndTaskEnabled = HotKeyEndTaskEnabled,
                HotKeyShowWindow = HotKeyShowWindow,
                HotKeyShowWindowEnabled = HotKeyShowWindowEnabled,
                IdleReminderEnabled = IdleReminderEnabled,
                IdleReminderMinutes = IdleReminderMinutes,
                IdleReminderMaxCount = IdleReminderMaxCount,
                RedmineUrl = string.IsNullOrWhiteSpace(RedmineBaseUrl)
                    ? null : RedmineBaseUrl.Trim(),
            };
            await _configLoader.SaveAsync(newConfig);

            // APIキーのみ暗号化保存 (ADR-0042)
            if (!string.IsNullOrWhiteSpace(RedmineApiKey))
            {
                await _redmineStore.SaveAsync(new RedmineCredential(RedmineApiKey.Trim()));
            }

            RequestShowInfo?.Invoke(
                "設定を保存しました",
                "設定を保存しました。\n\n一部の変更 (保存先など) は次回起動時に反映されます。");
            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke(
                "保存失敗",
                $"設定の保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>保存可能か (バリデーション)。</summary>
    private bool CanSave() => IsCutoffHourValid && IsDisplayCountValid;

    /// <summary>キャンセルボタン。</summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }

    /// <summary>ホットキーをデフォルト値に戻す (Phase 4-C)。</summary>
    [RelayCommand]
    private void ResetHotKeys()
    {
        // AppConfig.CreateDefault() のデフォルト値を使用
        var defaults = AppConfig.CreateDefault();

        HotKeyStartTask = defaults.HotKeyStartTask;
        HotKeyStartTaskEnabled = defaults.HotKeyStartTaskEnabled;
        HotKeyEndTask = defaults.HotKeyEndTask;
        HotKeyEndTaskEnabled = defaults.HotKeyEndTaskEnabled;
        HotKeyShowWindow = defaults.HotKeyShowWindow;
        HotKeyShowWindowEnabled = defaults.HotKeyShowWindowEnabled;
    }


    /// <summary>Redmine 接続テスト (Phase 6-C)。</summary>
    [RelayCommand(CanExecute = nameof(CanTestRedmine))]
    private async Task TestRedmineConnectionAsync()
    {
        RedmineTestResult = "接続中...";

        try
        {
            using var client = _clientFactory.Create(RedmineBaseUrl, RedmineApiKey);
            var (success, message) = await client.TestConnectionAsync();
            RedmineTestResult = message;
        }
        catch (Exception ex)
        {
            RedmineTestResult = $"エラー: {ex.Message}";
        }
    }

    private bool CanTestRedmine() =>
        !string.IsNullOrWhiteSpace(RedmineBaseUrl) &&
        !string.IsNullOrWhiteSpace(RedmineApiKey);
}