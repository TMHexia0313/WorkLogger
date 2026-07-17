using System.IO;
using Serilog;

namespace WorkLogger.Services;

/// <summary>
/// Serilog のロガーを初期化するヘルパー (v1.3.0, ADR-0022)。
/// </summary>
/// <remarks>
/// 出力先はアプリ診断専用の "app-logs" フォルダ。
/// 稼働記録 (data/logs, ADR-0023) とは役割が異なるため意図的に分離・別名とする。
/// 日次ローテーション、31 日保持。
/// </remarks>
public static class LoggingSetup
{
    /// <summary>
    /// 静的 <see cref="Log.Logger"/> を初期化する。アプリ起動時に一度だけ呼ぶ。
    /// </summary>
    /// <param name="baseDirectory">ログ出力の基準ディレクトリ (通常は exe のフォルダ)。</param>
    public static void Initialize(string baseDirectory)
    {
        var logDir = Path.Combine(baseDirectory, "app-logs");
        var logPath = Path.Combine(logDir, "app-.txt");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.File(
                path: logPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 31,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: 50_000_000,
                outputTemplate:
                    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}