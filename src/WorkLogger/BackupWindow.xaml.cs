using System.Windows;
using WorkLogger.ViewModels;

namespace WorkLogger;

public partial class BackupWindow : Window
{
    public BackupWindow(BackupViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}