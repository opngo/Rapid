using System.Diagnostics;
using System.IO;
using System.Windows;

namespace Rapid.Setup;
public partial class App : Application
{
    private Mutex? operation;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var silent = e.Args.Any(a => a.Equals("/S", StringComparison.OrdinalIgnoreCase));
        try {
            // Installed maintenance must not keep its own executable locked while
            // NSIS repairs/removes that directory. Single-file host has no sidecars.
            var own = Environment.ProcessPath!;
            if (Path.GetFullPath(own).Equals(Path.Combine(SetupEngine.InstallDirectory, "Setup.exe"), StringComparison.OrdinalIgnoreCase)) {
                if (silent) throw new InvalidOperationException("For awaited silent operations use the downloaded setup or the registered QuietUninstallString, not the installed interactive setup host.");
                var temporary = Path.Combine(Path.GetTempPath(), "rapid-maintenance-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temporary);
                var copy = Path.Combine(temporary, "Setup.exe"); File.Copy(own, copy);
                var child = new ProcessStartInfo(copy) { UseShellExecute = false };
                foreach (var arg in e.Args) child.ArgumentList.Add(arg);
                using var process = Process.Start(child) ?? throw new IOException("Could not open temporary maintenance setup.");
                Shutdown(0); return;
            }
            operation = new Mutex(true, "Local\\rapid.Setup.Operation", out var acquired);
            if (!acquired) throw new InvalidOperationException("Another rapid setup is already open.");
            var options = SetupOptions.Parse(e.Args);
            var uninstall = options.Uninstall; var delete = options.DeleteData;
            if (uninstall && !SetupEngine.Installed) throw new InvalidOperationException("No installed copy of rapid was found.");
            if (SystemParameters.HighContrast) {
                Resources["Surface"] = SystemColors.WindowBrush; Resources["Ink"] = SystemColors.WindowTextBrush;
                Resources["Muted"] = SystemColors.WindowTextBrush; Resources["Line"] = SystemColors.WindowTextBrush;
                Resources["Accent"] = SystemColors.HighlightBrush; Resources["OnAccent"] = SystemColors.HighlightTextBrush;
            }
            if (silent) { await SetupEngine.RunAsync(uninstall ? SetupAction.Uninstall : SetupAction.Install, delete, _ => { }); Shutdown(0); return; }
            var window = new MainWindow(uninstall, delete); MainWindow = window; window.Show();
        } catch (Exception ex) {
            if (!silent) MessageBox.Show(ex.Message, "rapid setup", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        operation?.Dispose(); base.OnExit(e);
        // Temporary maintenance hosts use a unique OS-temp folder. They can be
        // reclaimed by normal Windows temp cleanup after this process exits.
    }
}
