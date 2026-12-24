using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkLogger.Models;
using WorkLogger.Services;

namespace WorkLogger.ViewModels;

/// <summary>
/// 履歴編集画面の ViewModel (Phase 3-C)。
/// </summary>
/// <remarks>
/// <para>
/// 日付選択 (DatePicker) → その日のエントリを追加/編集/削除 → 保存。
/// 保存時は OverwriteIfUnchangedAsync で全書き換え + バックアップ (ADR-0025)。
/// </para>
/// <para>
/// Phase 3-B の ProjectMasterViewModel の応用 (CRUD + マスター・ディテール)。
/// </para>
/// </remarks>
public partial class HistoryEditViewModel : ObservableObject
{
    private readonly IStorageService _storage;
    private readonly IReadOnlyList<ProjectMaster> _activeProjects;
    private IReadOnlyList<WorkEntry> _snapshot = [];
    private int _loadVersion;
    private DateOnly? _loadedDate;
    private DateTime _selectedDate = DateTime.Today;

    public DateTime SelectedDate
    {
        get => _selectedDate;
        set
        {
            if (IsSaving || !SetProperty(ref _selectedDate, value)) return;
            CurrentLoad = LoadEntriesAsync();
        }
    }

    public Task CurrentLoad { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeDate))]
    private bool _isSaving;

    public bool CanChangeDate => !IsSaving;
    public bool CanEdit => !IsSaving && _loadedDate == DateOnly.FromDateTime(SelectedDate);

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanEdit));
        SaveCommand.NotifyCanExecuteChanged();
        AddCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        ReturnToUnsentCommand.NotifyCanExecuteChanged();
    }

    // ─── エントリ一覧 ───

    /// <summary>選択日の編集中エントリ一覧。</summary>
    public ObservableCollection<HistoryEditItemViewModel> Entries { get; } = new();

    // ─── 選択中エントリ (ディテール) ───

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand), nameof(ReturnToUnsentCommand))]
    private HistoryEditItemViewModel? _selectedEntry;

    // ─── View への通知イベント ───

    public event Action<bool>? RequestClose;
    public event Func<string, bool>? RequestConfirmDelete;
    public event Func<string, bool>? RequestConfirmReturnToUnsent;
    public event Action<string, string>? RequestShowInfo;
    public event Action<string, string>? RequestShowError;

    // ─── コンストラクタ ───

    public HistoryEditViewModel(IStorageService storage, IReadOnlyList<ProjectMaster> activeProjects)
    {
        _storage = storage;
        _activeProjects = activeProjects;
    }

    // ─── 日付変更時の自動読み込み ───

    public async Task LoadEntriesAsync()
    {
        if (IsSaving) return;
        var version = ++_loadVersion;
        var businessDate = DateOnly.FromDateTime(SelectedDate);
        _loadedDate = null;
        RefreshCommands();
        SelectedEntry = null;
        Entries.Clear();
        try
        {
            var entries = await _storage.ReadByBusinessDateAsync(businessDate);
            if (version != _loadVersion) return;

            _snapshot = entries;
            // Work エントリのみ編集画面に表示
            foreach (var entry in entries.Where(e => e.Type == EntryType.Work))
            {
                Entries.Add(new HistoryEditItemViewModel(entry, _activeProjects));
            }

            SelectedEntry = Entries.FirstOrDefault();
            _loadedDate = businessDate;
            RefreshCommands();
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            RequestShowError?.Invoke("読み込み失敗",
                $"履歴の読み込みに失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
        }
    }

    // ─── コマンド ───

    /// <summary>新規エントリを追加する (Create)。</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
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
        if (!CanEdit || SelectedEntry is null) return;

        var confirmed = RequestConfirmDelete?.Invoke(
            $"このエントリを削除しますか?\n\n" +
            $"時刻: {SelectedEntry.StartHour}:{SelectedEntry.StartMinute}-{SelectedEntry.EndHour}:{SelectedEntry.EndMinute}\n" +
            $"内容: {SelectedEntry.Description}\n\n" +
            (SelectedEntry.HasSubmission ? "Redmine 側の工数は削除されません。\n" : "") +
            $"(保存時に確定されます。保存前ならキャンセルで元に戻せます)") ?? false;

        if (confirmed)
        {
            Entries.Remove(SelectedEntry);
            SelectedEntry = Entries.FirstOrDefault();
        }
    }
    private bool CanDelete() => CanEdit && SelectedEntry is not null;

    private bool CanReturnToUnsent() => CanEdit && SelectedEntry is { CanReturnToUnsent: true };

    [RelayCommand(CanExecute = nameof(CanReturnToUnsent))]
    private void ReturnToUnsent()
    {
        if (!CanReturnToUnsent() || SelectedEntry is not { } entry) return;
        var confirmed = RequestConfirmReturnToUnsent?.Invoke(
            $"「{entry.Description}」を未送信に戻しますか？\n\n" +
            "Redmine 側の既存の登録は残ります。再送すると二重登録になる可能性があります。\n" +
            "履歴を保存すると確定します。送信は別途、送信画面で行ってください。");
        if (confirmed != true) return;

        entry.ReturnToUnsent();
        ReturnToUnsentCommand.NotifyCanExecuteChanged();
    }

    /// <summary>全エントリを保存する (全書き換え + バックアップ)。</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task SaveAsync()
    {
        if (!CanEdit) return;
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
        var allEntries = models.Concat(_snapshot.Where(e => e.Type != EntryType.Work)).ToList();

        IsSaving = true;
        RefreshCommands();
        try
        {
            // 全書き換え + バックアップ (ADR-0025)
            await _storage.OverwriteIfUnchangedAsync(businessDate, _snapshot, allEntries);
        }
        catch (Exception ex)
        {
            RequestShowError?.Invoke(
                "保存失敗",
                $"保存に失敗しました。\n\n{ex.GetType().Name}: {ex.Message}");
            return;
        }
        finally
        {
            IsSaving = false;
            RefreshCommands();
        }

        var notice = models.Any(e => e.EditedAfterSync)
            ? "\n送信後に変更した作業があります。Redmine の登録内容は変更されません。" : "";
        RequestShowInfo?.Invoke("保存しました", $"{businessDate:yyyy-MM-dd} の履歴を保存しました。({models.Count} 件)" + notice);
        RequestClose?.Invoke(true);
    }

    /// <summary>キャンセル。</summary>
    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }
}