using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace ParadiseVPN.App;

public partial class App : Application
{
    private MainWindow? _window;
    private AppInstance? _instance;

    public App()
    {
        StartupDiagnostics.Write("App constructor started.");
        UnhandledException += App_UnhandledException;
        try
        {
            AppLanguage.ApplySaved();
            StartupDiagnostics.Write("Saved culture applied.");
            InitializeComponent();
            StartupDiagnostics.Write("App XAML initialized.");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.ShowFatal("App construction failed.", exception);
            throw;
        }
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var instance = AppInstance.FindOrRegisterForKey("ParadiseVPN");
            if (!instance.IsCurrent)
            {
                await instance.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
                Exit();
                return;
            }

            _instance = instance;
            _instance.Activated += (_, _) =>
            {
                var window = _window;
                window?.DispatcherQueue.TryEnqueue(window.ShowFromTray);
            };
            StartupDiagnostics.Write("Creating the main window.");
            _window = new MainWindow();
            _window.Activate();
            if (Environment.GetCommandLineArgs().Contains("--background", StringComparer.OrdinalIgnoreCase))
                _window.HideForAutostart();
            StartupDiagnostics.Write("Main window activated.");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.ShowFatal("Main window creation failed.", exception);
            // Without a window the WinUI message loop can remain alive invisibly
            // and keep all self-contained runtime files locked.
            Environment.Exit(1);
        }
    }

    private static void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args) =>
        StartupDiagnostics.ShowFatal("Unhandled WinUI exception.", args.Exception);
}
