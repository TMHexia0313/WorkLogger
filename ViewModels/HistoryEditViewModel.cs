using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DocumentFormat.OpenXml.Vml.Office;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// 履歴編集画面の ViewModel (Phase 3-C)。
/// </summary>
/// <remarks>
/// <para>
/// 日付選択 (DatePicker) → その日のエントリを追加/編集/削除 → 保存。
/// 保存時は OverwriteByBusinessDateAsync で全書き換え + バックアップ (ADR-0025)。
/// </para>
/// <para>
/// Phase 3-B の ProjectMasterViewModel の応用 (CRUD + マスター・ディテール)。
/// </para>
/// </remarks>
public partial class HistoryEditViewModel : ObservableObject
{
    private readonly IStorageService _storage;
    private readonly IReadOnlyList<ProjectMaster> _activeProjects;
    // 編集対象外の BusinessStart エントリを保持 (保存時に書き戻す)
    private List<WorkEntry> _preservedBusinessEntries = new();

    // ─── 日付選択 ───

    /// <summary>編集対象の日付 (DatePicker)。</summary>
    [ObservableProperty]
    private DateTime _selectedDate = DateTime.Today;

    // ─── エントリ一覧 ───

    /// <summary>選択日の編集中エントリ一覧。</summary>
    public ObservableCollection<HistoryEditItemViewModel> Entries { get; } = new();

    // ─── 選択中エントリ (ディテール) ───

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private HistoryEditItemViewModel? _selectedEntry;

    // ─── View への通知イベント ───

    public event Action<bool>? RequestClose;
    public event Func<string, bool>? RequestConfirmDelete;
    public event Action<string, string>? RequestShowInfo;
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public HistoryEditViewModel(IStorageService storage, IReadOnlyList<ProjectMaster> activeProjects)
    {
        _storage = storage;
        _activeProjects = activeProjects;
    }

    // ─── 日付変更時の自動読み込み ───

    partial void OnSelectedDateChanged(DateTime value)
    {
        _ = LoadEntriesAsync();
    }

    /// <summary>選択日のエントリを読み込む。</summary>
    public async Task LoadEntriesAsync()
    {
        try
        {
            var businessDate = DateOnly.FromDateTime(SelectedDate);
            var entries = await _storage.ReadByBusinessDateAsync(businessDate);

            // BusinessStart は編集対象外として保持 (日跨ぎ判断用、Hexia の指摘)
            _preservedBusinessEntries = entries
                .Where(e => e.Type == EntryType.BusinessStart)
                .ToList();

            // Work エントリのみ編集画面に表示
            Entries.Clear();
            foreach (var entry in entries.Where(e => e.Type == EntryType.Work))
            {
                Entries.Add(new HistoryEditItemViewModel(entry, _activeProjects));
            }

            SelectedEntry = Entries.FirstOrDefault();
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke("読み込み失敗",
                $"履歴の読み込みに失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    // ─── コマンド ───

    /// <summary>新規エントリを追加する (Create)。</summary>
    [RelayCommand]
    private void Add()
    {
        var businessDate = DateOnly.FromDateTime(SelectedDate);
        // 選択日の 09:00 を初期値に
        var baseTime = new DateTimeOffset(
            businessDate.ToDateTime(new TimeOnly(9, 0)),
            TimeSpan.FromHours(9));

        var newEntry = new HistoryEditItemViewModel(businessDate, baseTime, _activeProjects);
        Entries.Add(newEntry);
        SelectedEntry = newEntry;
    }

    /// <summary>選択中エントリを削除する (Delete、物理削除)。</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        if (SelectedEntry is null) return;

        var confirmed = RequestConfirmDelete?.Invoke(
            $"このエントリを削除しますか?\n\n" +
            $"時刻: {SelectedEntry.StartHour}:{SelectedEntry.StartMinute}-{SelectedEntry.EndHour}:{SelectedEntry.EndMinute}\n" +
            $"内容: {SelectedEntry.Description}\n\n" +
            $"(保存時に確定されます。保存前ならキャンセルで元に戻せます)") ?? false;

        if (confirmed)
        {
            Entries.Remove(SelectedEntry);
            SelectedEntry = Entries.FirstOrDefault();
        }
    }
    private bool CanDelete() => SelectedEntry is not null;

    /// <summary>全エントリを保存する (全書き換え + バックアップ)。</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        var businessDate = DateOnly.FromDateTime(SelectedDate);

        // バリデーション + WorkEntry 変換
        var models = new List<WorkEntry>();
        foreach (var item in Entries)
        {
            WorkEntry model;
            try
            {
                model = item.ToModel();  // 時刻パース含む
            }
            catch (FormatException)
            {
                RequestShowError?.Invoke(
                    "入力エラー",
                    $"時刻の形式が不正です (HH:mm 形式で入力)。\n" +
                    $"問題のエントリ: {item.Description}");
                return;
            }

            // 時刻の妥当性: 開始 < 終了 (終了がある場合)
            if (model.EndTime is { } end && end < model.StartTime)
            {
                RequestShowError?.Invoke(
                    "入力エラー",
                    $"終了時刻が開始時刻より前です。\n" +
                    $"エントリ: {item.Description}\n" +
                    $"開始: {item.StartHour}:{item.StartMinute}, 終了: {item.EndHour}:{item.EndMinute}");
                return;
            }

            models.Add(model);
        }
        var allEntries = models.Concat(_preservedBusinessEntries).ToList();

        try
        {
            // 全書き換え + バックアップ (ADR-0025)
            await _storage.OverwriteByBusinessDateAsync(businessDate, allEntries);

            RequestShowInfo?.Invoke(
                "保存しました",
                $"{businessDate:yyyy-MM-dd} の履歴を保存しました。\n" +
                $"({models.Count} 件、バックアップも作成)");

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke(
                "保存失敗",
                $"保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }
}