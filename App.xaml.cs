using LT95Studio.Services;
using Microsoft.UI.Xaml;

namespace LT95Studio;

public partial class App : Application
{
    public static Lt95HidService Hid { get; } = new();
    public static LocalStoreService Store { get; } = new();
    public static MainWindow? CurrentWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        CurrentWindow = new MainWindow();
        bool isAutoRun = Environment.GetCommandLineArgs()
            .Any(a => string.Equals(a, "--autorun", StringComparison.OrdinalIgnoreCase));

        if (isAutoRun && Store.Data.Preferences.StartMinimizedToTray)
        {
            CurrentWindow.HideToTray();
        }
        else
        {
            CurrentWindow.Activate();
        }
    }
}
