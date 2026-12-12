using Avalonia.Controls;
using Avalonia.Interactivity;
using CleanupAll.App.ViewModels;

namespace CleanupAll.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void SetNav(int idx)
    {
        if (DataContext is MainViewModel vm) vm.SelectedViewIndex = idx;
        NavDashboard.Classes.Set("active", idx == 0);
        NavRam.Classes.Set("active", idx == 1);
        NavDisk.Classes.Set("active", idx == 2);
        NavReports.Classes.Set("active", idx == 3);
    }

    private void NavDashboard_Click(object? sender, RoutedEventArgs e) => SetNav(0);
    private void NavRam_Click(object? sender, RoutedEventArgs e) => SetNav(1);
    private void NavDisk_Click(object? sender, RoutedEventArgs e) => SetNav(2);
    private void NavReports_Click(object? sender, RoutedEventArgs e) => SetNav(3);

    private void ViewRam_Click(object? sender, RoutedEventArgs e) => SetNav(1);
    private void ViewDisk_Click(object? sender, RoutedEventArgs e) => SetNav(2);
    private void ViewReports_Click(object? sender, RoutedEventArgs e) => SetNav(3);
}
