using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using WorkLogger.Models.Backup;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// バックアップのエクスポート/インポート画面の ViewModel (v1.3.0, ADR-0024)。
/// </summary>
public partial class BackupViewModel : ObservableObject
{
    private readonly BackupService _backupService;
    private readonly string _appVersion;

    // ── エクスポート対象の選択 ──
    [ObservableProperty] private bool _includeConfig = true;
    [ObservableProperty] private bool _includeProjects = true;
    [ObservableProperty] private bool _includeWorkLogs = false;

    // ── 結果表示 ──
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isBusy;

    public BackupViewModel(BackupService backupService, string appVersion)
    {
        _backupService = backupService;
        _appVersion = appVersion;
    }

    /// <summary>選択状態から <see cref="BackupScope"/> を組み立てる。</summary>
    private BackupScope BuildScope()
    {
        var scope = BackupScope.None;
        if (IncludeConfig) scope |= BackupScope.Config;
        if (IncludeProjects) scope |= BackupScope.Projects;
        if (IncludeWorkLogs) scope |= BackupScope.WorkLogs;
        return scope;
    }

    // ── エクスポート ──────────────────────────────

    [RelayCommand]
    private async Task ExportAsync()
    {
        var scope = BuildScope();
        if (scope == BackupScope.None)
        {
            StatusMessage = "エクスポート対象を1つ以上選択してください。";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "バックアップの保存先",
            Filter = "ZIP ファイル (*.zip)|*.zip",
            FileName = $"worklogger-backup-{DateTimeOffset.Now:yyyyMMdd_HHmmss}.zip"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            IsBusy = true;
            StatusMessage = "エクスポート中...";
            int count = await _backupService.ExportAsync(scope, dialog.FileName, _appVersion);
            StatusMessage = $"エクスポート完了: {count} 項目を保存しました。\n{dialog.FileName}";
            Serilog.Log.Information("バックアップをエクスポート: {Count}項目 → {Path}",
                count, dialog.FileName);
        }
        catch (Exception ex)
        {
            StatusMessage = $"エクスポートに失敗しました: {ex.Message}";
            Serilog.Log.Error(ex, "バックアップのエクスポートに失敗");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ── インポート ────────────────────────────────

    [RelayCommand]
    private async Task ImportAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "インポートするファイルを選択",
            Filter = "バックアップ (*.zip;*.json)|*.zip;*.json|ZIP (*.zip)|*.zip|JSON (*.json)|*.json"
        };
        if (dialog.ShowDialog() != true) return;

        var source = BackupPlanner.DetectSource(dialog.FileName);
        if (source.Kind == ImportSourceKind.Unsupported)
        {
            StatusMessage = "対応していないファイルです。ZIP または config.json / projects.json を選択してください。";
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = "インポート中...";

            if (source.Kind == ImportSourceKind.Zip)
            {
                int count = await _backupService.ImportZipAsync(dialog.FileName);
                StatusMessage =
                    $"インポート完了: {count} 項目を復元しました。\n" +
                    "既存ファイルは .bak として退避しました。\n" +
                    "反映には WorkLogger の再起動が必要です。";
                Serilog.Log.Information("ZIPバックアップをインポート: {Count}項目", count);
            }
            else // SingleJson
            {
                bool ok = await _backupService.ImportSingleJsonAsync(dialog.FileName);
                StatusMessage = ok
                    ? "インポート完了: 既存ファイルは .bak として退避しました。\n反映には再起動が必要です。"
                    : "インポートできませんでした。";
                Serilog.Log.Information("単体JSONをインポート: {File} 成否={Ok}",
                    Path.GetFileName(dialog.FileName), ok);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"インポートに失敗しました: {ex.Message}";
            Serilog.Log.Error(ex, "バックアップのインポートに失敗");
        }
        finally
        {
            IsBusy = false;
        }
    }
}