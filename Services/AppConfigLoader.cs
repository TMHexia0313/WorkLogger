using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Serilog;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// アプリケーション設定 (config.json) の読み込みを担うサービス。
/// v1.4.0 (ADR-0041): 保存先を exe直下 → exe直下/conf/ へ統一。旧位置からの
/// 起動時フォールバック移行 (読込→スキーマ更新→新位置書込→旧保持) に対応。
/// </summary>
public class AppConfigLoader
{
    private const string ConfigFileName = "config.json";
    private const string ConfDirName = "conf";

    private readonly string _newPath;   // conf/config.json (新・正)
    private readonly string _oldPath;   // exe直下/config.json (旧・移行元)
    private readonly JsonSerializerOptions _jsonOptions;

    public string? LastLoadError { get; private set; }

    /// <param name="configDirectory">
    /// 基準ディレクトリ。省略時はカレント (exe と同じフォルダ想定)。
    /// 新位置は {baseDir}/conf/config.json、旧位置は {baseDir}/config.json。
    /// </param>
    public AppConfigLoader(string? configDirectory = null)
    {
        var baseDir = configDirectory ?? Directory.GetCurrentDirectory();
        _newPath = Path.Combine(baseDir, ConfDirName, ConfigFileName);
        _oldPath = Path.Combine(baseDir, ConfigFileName);

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }

    public async Task<AppConfig> LoadAsync(CancellationToken cancellationToken = default)
    {
        LastLoadError = null;

        var source = ConfigMigrationPlanner.DecideSource(
            newExists: File.Exists(_newPath),
            oldExists: File.Exists(_oldPath));

        return source switch
        {
            ConfigMigrationPlanner.ConfigSource.UseNew
                => await LoadFromNewAsync(cancellationToken),
            ConfigMigrationPlanner.ConfigSource.MigrateFromOld
                => await MigrateFromOldAsync(cancellationToken),
            _ => await CreateAndSaveDefaultAsync(cancellationToken),
        };
    }

    /// <summary>新位置から読み、必要ならスキーマ移行して返す。</summary>
    private async Task<AppConfig> LoadFromNewAsync(CancellationToken ct)
    {
        var config = await ReadOrNullAsync(_newPath, ct);
        if (config is null) return AppConfig.CreateDefault();

        var action = ConfigMigrationPlanner.DecideSchemaAction(
            config.SchemaVersion, AppConfig.CurrentSchema);

        if (action == ConfigMigrationPlanner.SchemaAction.Migrate)
        {
            config = MigrateSchema(config);           // 将来のスキーマ変換フック
            await SaveAsync(config, ct);              // 上げた版数を書き戻す
            Log.Information("config スキーマを v{Old}→v{New} へ移行しました。",
                config.SchemaVersion, AppConfig.CurrentSchema);
        }
        else if (action == ConfigMigrationPlanner.SchemaAction.Downgrade)
        {
            Log.Warning("config のスキーマ v{Cfg} が現行 v{Cur} より新しいです。" +
                "新しいバージョンで作成された設定の可能性があります。",
                config.SchemaVersion, AppConfig.CurrentSchema);
        }
        return config;
    }

    /// <summary>旧位置(exe直下)から読み、新位置(conf/)へ移行する。旧ファイルは残す。</summary>
    private async Task<AppConfig> MigrateFromOldAsync(CancellationToken ct)
    {
        var config = await ReadOrNullAsync(_oldPath, ct) ?? AppConfig.CreateDefault();
        config = MigrateSchema(config);               // SchemaVersion を現行へ
        await SaveAsync(config, ct);                  // 新位置 conf/ に書く
        Log.Information(
            "旧 config ({Old}) を検出し、新位置 ({New}) へ移行しました。" +
            "旧ファイルは残置していますが、以後は新位置が使用されます。",
            _oldPath, _newPath);
        return config;
    }

    private async Task<AppConfig> CreateAndSaveDefaultAsync(CancellationToken ct)
    {
        var defaults = AppConfig.CreateDefault();
        try { await SaveAsync(defaults, ct); }
        catch (Exception ex)
        {
            LastLoadError = $"config.json の初期生成に失敗しました: {ex.Message}";
        }
        return defaults;
    }

    /// <summary>スキーマを現行へ引き上げる。今は版数の付与のみ (0→1)。</summary>
    private static AppConfig MigrateSchema(AppConfig config)
        => config.SchemaVersion == AppConfig.CurrentSchema
            ? config
            : config with { SchemaVersion = AppConfig.CurrentSchema };

    /// <summary>指定パスから読む。壊れていれば LastLoadError を立てて null。</summary>
    private async Task<AppConfig?> ReadOrNullAsync(string path, CancellationToken ct)
    {
        try
        {
            string json = await File.ReadAllTextAsync(path, ct);
            var config = JsonSerializer.Deserialize<AppConfig>(json, _jsonOptions);
            if (config is null)
                LastLoadError = $"config.json が null にデシリアライズされました: {path}";
            return config;
        }
        catch (JsonException ex)
        {
            LastLoadError = $"config.json のパースに失敗しました: {ex.Message}";
            return null;
        }
        catch (IOException ex)
        {
            LastLoadError = $"config.json の読み込みに失敗しました: {ex.Message}";
            return null;
        }
    }

    /// <summary>設定を新位置 (conf/config.json) に書き込む。</summary>
    public async Task SaveAsync(AppConfig config, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_newPath)!);
        string json = JsonSerializer.Serialize(config, _jsonOptions);
        await File.WriteAllTextAsync(
            _newPath, json,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);
    }
}