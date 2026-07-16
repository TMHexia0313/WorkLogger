using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// スマホ記録取り込み画面の ViewModel (Phase 8)。
/// </summary>
/// <remarks>
/// Teams テキストを貼り付け → 解析 → 各行にプロジェクト・作業分類を
/// 手動紐付け → JSONL に取り込み。
/// </remarks>
public partial class ImportViewModel : ObservableObject
{
    private readonly ImportParser _parser;
    private readonly IStorageService _storage;
    private readonly IReadOnlyList<ProjectMaster> _activeProjects;

    /// <summary>貼り付けテキスト。</summary>
    [ObservableProperty]
    private string _pasteText = "";

    /// <summary>ステータスメッセージ。</summary>
    [ObservableProperty]
    private string _statusMessage = "Teams で受け取ったテキストを貼り付けて「解析」を押してください。";

    /// <summary>取り込み対象一覧。</summary>
    public ObservableCollection<ImportItemViewModel> Items { get; } = new();

    /// <summary>一覧で選択中の行 (編集エリアと連動、方針C)。</summary>
    [ObservableProperty]
    private ImportItemViewModel? _selectedItem;

    // ─── イベント ───

    public event Action<bool>? RequestClose;
    public event Action<string, string>? RequestShowInfo;
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public ImportViewModel(
        ImportParser parser,
        IStorageService storage,
        IReadOnlyList<ProjectMaster> activeProjects)
    {
        _parser = parser;
        _storage = storage;
        _activeProjects = activeProjects;
    }

    // ─── 解析 ───

    /// <summary>貼り付けテキストを解析して一覧に反映 (重複チェック付き)。</summary>
    [RelayCommand]
    private async Task ParseAsync()
    {
        var result = _parser.Parse(PasteText);

        Items.Clear();

        // 業務日ごとに既存レコードをキャッシュ (重複チェック用)
        var existingCache = new Dictionary<DateOnly, IReadOnlyList<WorkEntry>>();

        foreach (var record in result.Records.OrderBy(r => r.StartTime))
        {
            var item = new ImportItemViewModel(record, _activeProjects);

            // 重複チェック: この業務日の既存を取得 (キャッシュ)
            var businessDate = item.BusinessDate;
            if (!existingCache.TryGetValue(businessDate, out var existing))
            {
                existing = await _storage.ReadByBusinessDateAsync(businessDate);
                existingCache[businessDate] = existing;
            }

            // 内容 + 開始 + 終了 が一致するか
            bool isDup = existing.Any(e =>
                e.Type == EntryType.Work &&
                e.Description == record.Description &&
                e.StartTime == record.StartTime &&
                e.EndTime == record.EndTime);

            if (isDup)
            {
                item.IsDuplicate = true;
                item.IsSelected = false;  // 重複はデフォルトで取込対象外
            }

            Items.Add(item);
        }

        // メッセージ
        if (result.Records.Count == 0)
        {
            StatusMessage = "解析できるレコードがありませんでした。";
        }
        else
        {
            var dupCount = Items.Count(i => i.IsDuplicate);
            var msg = $"{result.Records.Count} 件を解析しました。";
            if (dupCount > 0)
            {
                msg += $" ({dupCount} 件は取り込み済みのため除外)";
            }
            if (result.SkippedLines.Count > 0)
            {
                msg += $" ({result.SkippedLines.Count} 行スキップ)";
            }
            StatusMessage = msg;
        }
    }

    // ─── 取り込み ───

    /// <summary>選択した行を JSONL に取り込む。</summary>
    [RelayCommand]
    private async Task ImportAsync()
    {
        var selected = Items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            RequestShowError?.Invoke("未選択", "取り込む項目を選択してください。");
            return;
        }

        // プロジェクト & 作業分類(末端まで)の未確定チェック (論点5)
        var incomplete = selected.Where(i => !i.IsResolved).ToList();
        if (incomplete.Count > 0)
        {
            RequestShowError?.Invoke("未入力",
                $"{incomplete.Count} 件でプロジェクトまたは作業分類が未確定です。\n" +
                $"全ての取り込み対象で、作業分類を末端まで選択してください。");
            return;
        }

        try
        {
            int count = 0;
            foreach (var item in selected)
            {
                var entry = item.ToWorkEntry();
                if (entry is null) continue;   // 念のため二重ガード (論点5)
                await _storage.AppendAsync(entry);
                count++;
            }

            RequestShowInfo?.Invoke("取り込み完了",
                $"{count} 件の作業を取り込みました。");

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("取り込み失敗",
                $"取り込みに失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }


    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(false);
}