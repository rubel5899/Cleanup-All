using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using CleanupAll.App.ViewModels;
using CleanupAll.Core.Services;

namespace CleanupAll.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var log = new AppLogger();
            var elevation = new ElevationService();
            var ram = new RamCleanupService(elevation, log);
            var drives = new DriveCleanupService(log, elevation);
            var vm = new MainViewModel(ram, drives, elevation, log);
            var window = new MainWindow();
            vm.ConfirmRequested = async (text, title) =>
            {
                var dlg = new MessageDialogWindow(text, title, true);
                await dlg.ShowDialog(window);
                return dlg.Result;
            };
            vm.NotifyRequested = async (text, title) =>
            {
                var dlg = new MessageDialogWindow(text, title, false);
                await dlg.ShowDialog(window);
            };
            vm.RequestShutdown = () => desktop.Shutdown();
            window.DataContext = vm;
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }

    private sealed class MessageDialogWindow : Window
    {
        public bool Result { get; private set; }

        public MessageDialogWindow(string text, string title, bool showCancel)
        {
            Title = title;
            Width = 440;
            SizeToContent = SizeToContent.Height;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Content = BuildContent(text, showCancel);
        }

        private Border BuildContent(string text, bool showCancel)
        {
            var body = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#17212B")) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10, Margin = new Thickness(0, 16, 0, 0) };
            if (showCancel)
            {
                var cancel = new Button { Content = "No" };
                cancel.Classes.Add("secondary");
                cancel.Click += (_, _) => { Result = false; Close(false); };
                buttons.Children.Add(cancel);
                var yes = new Button { Content = "Yes" };
                yes.Classes.Add("primary");
                yes.Click += (_, _) => { Result = true; Close(true); };
                buttons.Children.Add(yes);
            }
            else
            {
                var ok = new Button { Content = "OK" };
                ok.Classes.Add("primary");
                ok.Click += (_, _) => { Result = true; Close(true); };
                buttons.Children.Add(ok);
            }
            var stack = new StackPanel { Spacing = 0 };
            stack.Children.Add(body);
            stack.Children.Add(buttons);
            return new Border
            {
                Background = new SolidColorBrush(Color.Parse("#FFFFFF")),
                Padding = new Thickness(20),
                Child = stack
            };
        }
    }
}
