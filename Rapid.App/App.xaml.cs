using Microsoft.UI.Xaml;

namespace Rapid.App;

public partial class App : Application
{
    private static readonly object LogGate = new();
    private MainWindow? _window;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
    private bool _showRequested;
    private bool _launchCompleted;

    /// <summary>Beside the settings rather than in %TEMP%, where disk cleanup deletes it
    /// just when someone needs it for a bug report.</summary>
    internal static readonly string StartupLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rapid", "rapid.log");

    /// <summary>Past this the log is rolled over to rapid.old.log, so it cannot grow forever.</summary>
    private const long MaxLogBytes = 2 * 1024 * 1024;

    public App()
    {
        RequestedTheme = ApplicationTheme.Dark;
        InitializeComponent();

        Rapid.Core.AppLog.Sink = Log;

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log($"AppDomain exception: {e.ExceptionObject}");
        UnhandledException += (_, e) =>
        {
            // These arrive from UI handlers (a dialog asked to open while another is up, a
            // file picker refusing a folder). The downloads are fine and the queue autosaves,
            // so losing the whole app over one button is the worse outcome.
            Log($"WinUI exception: {e.Exception}");
            e.Handled = true;
            if (!_launchCompleted) {
                ShowStartupFailure(e.Exception);
                Environment.ExitCode = 1;
                Exit();
            }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try {
            Log("Launch: configuring storage");
            Services.StartupRegistration.InitializeStorage();
            Rapid.Core.ToolBox.CustomDirectory = Rapid.Core.AppSettings.Load().ToolDirectory;
            Log("Launch: constructing main window");
            _window = new MainWindow();
            Log("Launch: activating main window");
            _window.Activate();
            _window.CompleteStartupVisibility(_showRequested);
            _launchCompleted = true;
            RequestOpenFiles(Services.FileOpenRelay.Supported(Environment.GetCommandLineArgs().Skip(1)));
            // Optional startup-task discovery and extension copying cannot gate the first window.
            _ = InitializeOptionalServicesAsync();
        } catch (Exception exception) {
            Log("Launch exception: " + exception);
            ShowStartupFailure(exception);
            Environment.ExitCode = 1;
            Exit();
        }
    }

    private static async Task InitializeOptionalServicesAsync()
    {
        try { await Services.StartupRegistration.InitializeAsync(); }
        catch (Exception ex) { Log("Optional startup integration failed: " + ex); }
    }

    internal void RequestOpenFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        _dispatcher.TryEnqueue(async () => {
            if (_window is null) return;
            _showRequested = true;
            _window.ShowMainWindow();
            await _window.OpenAssociatedFilesAsync(paths);
        });
    }

    internal void RequestShowWindow()
    {
        _dispatcher.TryEnqueue(() => {
            _showRequested = true;
            _window?.ShowMainWindow();
        });
    }

    internal static void ShowStartupFailure(Exception exception)
    {
        MessageBox(0, "Rapid could not open its window.\n\n" + exception.Message +
            "\n\nDetails: " + StartupLogPath +
            "\n\nUse Recover-Rapid.ps1 to reset hidden-start options without deleting downloads.",
            "Rapid startup error", 0x10);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int MessageBox(nint window, string text, string caption, uint flags);

    internal static void Log(string message)
    {
        try
        {
            lock (LogGate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StartupLogPath)!);

                var existing = new FileInfo(StartupLogPath);
                if (existing.Exists && existing.Length > MaxLogBytes)
                    File.Move(StartupLogPath, Path.ChangeExtension(StartupLogPath, ".old.log"), overwrite: true);

                File.AppendAllText(StartupLogPath, $"{DateTime.Now:O} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never take the app down.
        }
    }
}
