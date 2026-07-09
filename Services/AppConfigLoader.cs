using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// アプリケーション設定 (<c>config.json</c>) の読み込みを担うサービス。
/// </summary>
/// <remarks>
/// <para>
/// <c>config.json</c> は exe と同じフォルダに配置される (ADR-0004)。
/// 未存在時はデフォルト値のファイルを自動生成する。
/// </para>
/// <para>
/// <strong>エラー耐性方針</strong>:
/// 設定ファイルが壊れていてもデフォルト値でアプリ起動を続行する。
/// ユーザーが後から設定を修復できるよう、アプリの起動を妨げない。
/// </para>
/// </remarks>
public class AppConfigLoader
{
    /// <summary>設定ファイル名（固定）。</summary>
    private const string ConfigFileName = "config.json";

    /// <summary>設定ファイルの完全パス。</summary>
    private readonly string _filePath;

    /// <summary>JSON シリアライザ設定。</summary>
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>読み込み時のエラー情報（デバッグ用）。エラーがなければ null。</summary>
    public string? LastLoadError { get; private set; }

    /// <summary>
    /// <see cref="AppConfigLoader"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="configDirectory">
    /// 設定ファイル配置ディレクトリ。省略時はカレントディレクトリ (exe と同じフォルダ想定)。
    /// </param>
    public AppConfigLoader(string? configDirectory = null)
    {
        var baseDir = configDirectory ?? Directory.GetCurrentDirectory();
        _filePath = Path.Combine(baseDir, ConfigFileName);

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }

    /// <summary>
    /// 設定を読み込む。ファイルが未存在または壊れている場合はデフォルト値を返す。
    /// </summary>
    /// <param name="cancellationToken">キャンセル要求トークン。</param>
    /// <returns>アプリケーション設定。読み込みエラー時は <see cref="AppConfig.CreateDefault"/>。</returns>
    /// <remarks>
    /// このメソッドは例外を投げない設計。エラーは <see cref="LastLoadError"/> で参照可能。
    /// </remarks>
    public async Task<AppConfig> LoadAsync(CancellationToken cancellationToken = default)
    {
        LastLoadError = null;

        // 未存在ならデフォルトで生成 → 保存 → 返却
        if (!File.Exists(_filePath))
        {
            var defaults = AppConfig.CreateDefault();
            try
            {
                await SaveAsync(defaults, cancellationToken);
            }
            catch (Exception ex)
            {
                // 書き込み失敗しても致命的ではない（読み込み専用として動ける）
                LastLoadError = $"config.json の初期生成に失敗しました: {ex.Message}";
            }
            return defaults;
        }

        // 読み込み試行
        try
        {
            string json = await File.ReadAllTextAsync(_filePath, cancellationToken);
            var config = JsonSerializer.Deserialize<AppConfig>(json, _jsonOptions);

            if (config is null)
            {
                LastLoadError = $"config.json の内容が null にデシリアライズされました: {_filePath}";
                return AppConfig.CreateDefault();
            }

            return config;
        }
        catch (JsonException ex)
        {
            LastLoadError = $"config.json のパースに失敗しました: {ex.Message}";
            return AppConfig.CreateDefault();
        }
        catch (IOException ex)
        {
            LastLoadError = $"config.json の読み込みに失敗しました: {ex.Message}";
            return AppConfig.CreateDefault();
        }
    }

    /// <summary>
    /// 設定をファイルに書き込む（内部利用、初回生成のみ）。
    /// </summary>
    public async Task SaveAsync(AppConfig config, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        string json = JsonSerializer.Serialize(config, _jsonOptions);

        await File.WriteAllTextAsync(
            _filePath,
            json,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);
    }
}