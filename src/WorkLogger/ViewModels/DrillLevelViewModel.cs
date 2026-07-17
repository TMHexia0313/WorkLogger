using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace WorkLogger.ViewModels;

/// <summary>
/// ドリルダウンの 1 階層 (ComboBox 1 つ分、Phase 9)。
/// </summary>
public partial class DrillLevelViewModel : ObservableObject
{
    /// <summary>この階層の選択肢。</summary>
    public IReadOnlyList<DrillItem> Options { get; }

    /// <summary>選択値。</summary>
    [ObservableProperty]
    private DrillItem? _selected;

    public DrillLevelViewModel(IReadOnlyList<DrillItem> options)
    {
        Options = options;
    }
}