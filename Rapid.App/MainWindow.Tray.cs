using Rapid.Core;
using Microsoft.UI.Windowing;
using Rapid.App.Dialogs;
using Rapid.App.Interop;
using Rapid.App.Services;

namespace Rapid.App;

/// <summary>
/// The notification area icon, and the window hiding that goes with it.
/// </summary>
public sealed partial class MainWindow
{
    private TrayIcon? _tray;

    /// <summary>
    /// Set when the app is genuinely shutting down, so "close to tray" knows to let the
    /// close through instead of hiding the window for the hundredth time.
    /// </summary>
    private bool _exiting;

    private void StartTray()
    {
        _tray?.Dispose();
        _tray = null;

        if (!_settings.ShowTrayIcon)
            return;

        try
        {
            _tray = new TrayIcon(
                Path.Combine(AppContext.BaseDirectory, "Assets", "rapid.ico"),
                "rapid Download Manager") { MenuTheme = () => RootGrid.ActualTheme };

            _tray.Activated += RestoreFromTray;
            _tray.AvailabilityLost += () => DispatcherQueue.TryEnqueue(() => {
                App.Log("Tray icon unavailable; restoring the main window for safety.");
                RestoreFromTray();
            });

            _tray.AddMenuItem("Show rapid", RestoreFromTray, "page:Downloads");
            _tray.AddMenuItem("Add download", () => DispatcherQueue.TryEnqueue(() => { RestoreFromTray(); NewDownload_Click(this, new Microsoft.UI.Xaml.RoutedEventArgs()); }), "Add download");
            _tray.AddMenuItem("Settings", () => DispatcherQueue.TryEnqueue(async () => { RestoreFromTray(); await OpenSettingsAsync(); }), "Open Settings");
            _tray.AddMenuItem("Open downloads folder", () => DispatcherQueue.TryEnqueue(() => OpenFolder_Click(this, new Microsoft.UI.Xaml.RoutedEventArgs())), "Open download folder");
            _tray.AddSeparator();
            _tray.AddMenuItem("Resume all", () => { if (!_settings.BackgroundDownloads) RestoreFromTray(); _downloads.ResumeAll(); }, "Resume all");
            _tray.AddMenuItem("Pause all", () => _downloads.PauseAll(), "Pause all");
            _tray.AddSubmenu("Speed limit", SpeedLimitChoices(), "Speed limit");
            _tray.AddSubmenu("Background downloads", [
                ("Continue when hidden", () => _settings.BackgroundDownloads, () => SetBackgroundDownloads(true)),
                ("Pause when hidden", () => !_settings.BackgroundDownloads, () => SetBackgroundDownloads(false)),
            ], "Continue downloads in the background");
            _tray.AddMenuItem("Open diagnostic log folder", () => {
                var folder = Path.GetDirectoryName(App.StartupLogPath)!;
                Directory.CreateDirectory(folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
            }, "Copy diagnostics");
            _tray.AddSeparator();
            _tray.AddMenuItem("Exit", ExitApplication, "Shut down the computer");
        }
        catch (Exception exception)
        {
            // The app is perfectly usable without it, so a shell that refuses the icon is
            // a log line rather than a failure.
            App.Log($"Could not create the tray icon: {exception.Message}");
            _tray = null;
        }
    }

    /// <summary>Hooks the window events that hiding depends on.</summary>
    private void WatchWindowState()
    {
        AppWindow.Closing += (_, args) =>
        {
            // Only intercept while there is an icon to restore from. Hiding the window with
            // no tray icon would leave the app running with no way back to it.
            if (!_exiting && _settings.CloseToTray && _tray?.IsAvailable == true)
            {
                args.Cancel = true;
                HideToTray();
            }
        };

        AppWindow.Changed += (_, args) =>
        {
            if (!args.DidPresenterChange || !_settings.MinimizeToTray || _tray?.IsAvailable != true)
                return;

            if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
                HideToTray();
        };
    }

    private bool _initialHidePending;
    internal void ShowMainWindow() => RestoreFromTray();

    internal void CompleteStartupVisibility(bool forceVisible)
    {
        var forceSwitch = Environment.GetCommandLineArgs().Any(x => x.Equals("--show", StringComparison.OrdinalIgnoreCase));
        // A manual launch must always be recoverable, regardless of a saved hidden-start setting.
        if (!forceVisible && !forceSwitch && _settings.StartMinimized && StartupRegistration.LaunchedHidden
            && !StartupRegistration.LaunchedFromProtocol && _tray?.IsAvailable == true)
        {
            _initialHidePending = true;
            DispatcherQueue.TryEnqueue(() => {
                if (_initialHidePending) HideToTray();
                _initialHidePending = false;
            });
        }
        else RestoreFromTray();
    }

    private void HideToTray()
    {
        if (_tray?.IsAvailable != true) return;
        if (!_settings.BackgroundDownloads) {
            _downloads.SetStartsSuspended(true);
            _downloads.Save();
        }
        AppWindow.Hide();
    }

    private void RestoreFromTray()
    {
        _initialHidePending = false;
        try
        {
            AppWindow.Show();
            _downloads.SetStartsSuspended(false);

            if (AppWindow.Presenter is OverlappedPresenter presenter)
                presenter.Restore();

            Activate();
            WindowFocus.BringToFront(this);
            // Never auto-resume items the user may have deliberately paused. The toolbar/tray offers Resume all.
        }
        catch (Exception exception)
        {
            App.Log($"Could not restore from the tray: {exception.Message}");
        }
    }

    private void ExitApplication()
    {
        _exiting = true;
        _downloads.SetStartsSuspended(true);
        _downloads.Save();
        _downloads.Queues.Save();
        _settings.Save();
        _policy.Release();
        _handoff?.Stop();
        _refresh.Stop();
        _tray?.Dispose();
        _tray = null;

        Microsoft.UI.Xaml.Application.Current.Exit();
    }

    /// <summary>
    /// Keeps the hover text current, so the icon answers "is anything still going?" without
    /// the window having to be opened.
    /// </summary>
    private void UpdateTrayTooltip()
    {
        if (_tray is null)
            return;

        var active = _downloads.Items.Count(i => i.IsRunning);

        if (active == 0)
        {
            _tray.SetTooltip("Rapid — idle");
            return;
        }

        var speed = _downloads.Items.Where(i => i.IsRunning).Sum(i => i.BytesPerSecond);
        _tray.SetTooltip($"Rapid — {active} active, {DownloadItem.FormatBytes((long)speed)}/s");
    }

    /// <summary>
    /// Speed limits one click away, for throttling during a call or a game without going
    /// through Settings. Other opens the setting itself for any value not listed.
    /// </summary>
    private IEnumerable<(string, Func<bool>, Action)> SpeedLimitChoices()
    {
        (string Label, long Bytes)[] presets =
        [
            ("No limit", 0),
            ("256 KiB/s", 256L * 1024),
            ("512 KiB/s", 512L * 1024),
            ("1 MiB/s", 1024L * 1024),
            ("2 MiB/s", 2L * 1024 * 1024),
            ("5 MiB/s", 5L * 1024 * 1024),
            ("10 MiB/s", 10L * 1024 * 1024),
            ("25 MiB/s", 25L * 1024 * 1024),
            ("50 MiB/s", 50L * 1024 * 1024),
        ];

        foreach (var (label, bytes) in presets)
            yield return (label, () => _settings.SpeedLimitBytesPerSecond == bytes, () => SetSpeedLimit(bytes));

        yield return ("Other…",
            () => presets.All(p => p.Bytes != _settings.SpeedLimitBytesPerSecond),
            () => DispatcherQueue.TryEnqueue(async () =>
            {
                RestoreFromTray();
                await OpenSettingsAsync(SettingsDialog.Section.Connections);
            }));
    }

    private void SetBackgroundDownloads(bool enabled)
    {
        _settings.BackgroundDownloads = enabled;
        _settings.Save();
        if (enabled) _downloads.SetStartsSuspended(false);
        else if (!AppWindow.IsVisible) HideToTray();
    }

    private void SetSpeedLimit(long bytesPerSecond)
    {
        _settings.SpeedLimitBytesPerSecond = bytesPerSecond;
        _settings.Save();
        _downloads.SetSpeedLimit(bytesPerSecond);
    }
}
