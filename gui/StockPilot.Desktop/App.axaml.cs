using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using StockPilot.Desktop.Services;
using StockPilot.Desktop.ViewModels;
using StockPilot.Desktop.Views;

namespace StockPilot.Desktop;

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
            desktop.MainWindow = new MainWindow();
        }

        AppIcon.ApplyDockIcon();

        base.OnFrameworkInitializationCompleted();
    }
}