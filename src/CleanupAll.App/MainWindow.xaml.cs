using System.Windows;
using CleanupAll.App.ViewModels;
using CleanupAll.Core.Services;

namespace CleanupAll.App;

public partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }

    public MainWindow()
    {
        InitializeComponent();
        var logger = new AppLogger();
        var elevation = new ElevationService();
        var ram = new RamCleanupService(elevation, logger);
        var drives = new DriveCleanupService(logger, elevation);
        ViewModel = new MainViewModel(ram, drives, elevation, logger);
        DataContext = ViewModel;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (sender is System.Windows.Controls.RadioButton rb && rb.Tag is string s && int.TryParse(s, out var idx))
            vm.SelectedViewIndex = idx;
    }

    private void ViewRam_Click(object sender, RoutedEventArgs e) { if (DataContext is MainViewModel vm) { vm.SelectedViewIndex = 1; NavRam.IsChecked = true; } }
    private void ViewDisk_Click(object sender, RoutedEventArgs e) { if (DataContext is MainViewModel vm) { vm.SelectedViewIndex = 2; NavDisk.IsChecked = true; } }
    private void ViewReports_Click(object sender, RoutedEventArgs e) { if (DataContext is MainViewModel vm) { vm.SelectedViewIndex = 3; NavReports.IsChecked = true; } }
}
