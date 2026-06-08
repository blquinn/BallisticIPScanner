using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BallisticIPScanner.ViewModels;
using BallisticIPScanner.Views;
using Microsoft.Extensions.Logging;

namespace BallisticIPScanner;

public partial class App : Application
{
    public static ILoggerFactory LoggerFactory { get; } = Microsoft.Extensions.Logging.LoggerFactory.Create(b =>
        b.AddConsole().AddDebug().SetMinimumLevel(LogLevel.Information));

    private static ILogger<App> Logger { get; } = LoggerFactory.CreateLogger<App>();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Logger.LogInformation("Application started");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}