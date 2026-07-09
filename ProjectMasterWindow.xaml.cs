using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

/// <summary>
/// プロジェクトマスタ編集ウィンドウ (Phase 3-B)。
/// </summary>
/// <remarks>
/// マスター・ディテール構成の CRUD 画面。MVVM。
/// View 固有の関心事 (MessageBox) をイベント経由で担当。
/// </remarks>
public partial class ProjectMasterWindow : Window
{
    public ProjectMasterViewModel ViewModel { get; }

    public ProjectMasterWindow(ProjectMasterViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        // イベント購読
        viewModel.RequestClose += HandleRequestClose;
        viewModel.RequestShowInfo += HandleRequestShowInfo;
        viewModel.RequestShowError += HandleRequestShowError;
    }

    private void HandleRequestClose(bool dialogResult)
    {
        DialogResult = dialogResult;
        Close();
    }

    private void HandleRequestShowInfo(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void HandleRequestShowError(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}