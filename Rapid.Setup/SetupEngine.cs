using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace Rapid.Setup;

internal enum SetupAction { Install, Repair, Uninstall }
internal static class SetupEngine
{
    internal static string InstallDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Rapid");
    internal static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rapid");
    internal static bool Installed => File.Exists(Path.Combine(InstallDirectory, "Uninstall.exe"));
    internal static string Version => typeof(SetupEngine).Assembly.GetName().Version?.ToString(3) ?? "1.6.9";
    internal static bool HasBundledEngine => typeof(SetupEngine).Assembly.GetManifestResourceNames().Contains("rapid.engine.exe");

    internal static ProcessStartInfo CreateStartInfo(string executable, string work, SetupAction action, bool deleteData, bool torrent = false, bool magnetFile = false, bool magnetProtocol = false)
    {
        if (deleteData && action != SetupAction.Uninstall) throw new ArgumentException("App-data deletion is only available during uninstall.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = work };
        if (action == SetupAction.Uninstall) {
            // NSIS consumes _?= as the final unquoted tail, including path spaces.
            start.Arguments = "/S " + (deleteData ? "/DELETESETTINGS " : "") + "_?=" + InstallDirectory;
        } else {
            start.ArgumentList.Add("/S");
            if (torrent) start.ArgumentList.Add("/TORRENT");
            if (magnetFile) start.ArgumentList.Add("/MAGNETFILE");
            if (magnetProtocol) start.ArgumentList.Add("/MAGNETPROTOCOL");
        }
        return start;
    }

    internal static async Task RunAsync(SetupAction action, bool deleteData, Action<string> report, bool torrent = false, bool magnetFile = false, bool magnetProtocol = false)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) || !Environment.Is64BitOperatingSystem)
            throw new InvalidOperationException("rapid requires 64-bit Windows 10 version 1809 or newer.");
        if (deleteData && action != SetupAction.Uninstall) throw new ArgumentException("App-data deletion is only available during uninstall.");
        if (action != SetupAction.Install && !Installed) throw new InvalidOperationException("No installed copy of rapid was found.");
        foreach (var name in new[] { "Rapid.App", "rapid" })
        foreach (var process in Process.GetProcessesByName(name)) {
            using (process) { if (!process.HasExited) throw new InvalidOperationException("Close rapid from its notification-area menu and stop headless CLI commands, then try again. Setup will not terminate your transfers."); }
        }
        var sessions = Path.Combine(DataDirectory, "cli-sessions");
        if (Directory.Exists(sessions)) foreach (var path in Directory.EnumerateFiles(sessions, "*.lock")) {
            try { using var lease = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { throw new InvalidOperationException("Stop headless CLI commands before updating or deleting shared app data. Setup will not terminate your transfers."); }
        }
        var work = Path.Combine(Path.GetTempPath(), "rapid-setup-engine-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try {
            report("Preparing the local setup engine…");
            var executable = Path.Combine(work, "engine.exe");
            if (action == SetupAction.Uninstall) {
                File.Copy(Path.Combine(InstallDirectory, "Uninstall.exe"), executable);
            } else if (HasBundledEngine) {
                using var source = typeof(SetupEngine).Assembly.GetManifestResourceStream("rapid.engine.exe")!;
                await using var output = new FileStream(executable, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
                await source.CopyToAsync(output);
            } else {
                var maintenance = Path.Combine(InstallDirectory, "Maintenance.exe");
                if (!File.Exists(maintenance)) throw new FileNotFoundException("The local repair engine is missing. Run a freshly built setup EXE.");
                File.Copy(maintenance, executable);
            }
            var start = CreateStartInfo(executable, work, action, deleteData, torrent, magnetFile, magnetProtocol);
            report(action == SetupAction.Uninstall ? "Removing program files…" : action == SetupAction.Repair ? "Restoring program files…" : "Installing program files and runtimes…");
            using var child = Process.Start(start) ?? throw new IOException("The setup engine could not be started.");
            await child.WaitForExitAsync();
            if (child.ExitCode != 0) throw new IOException($"The local setup engine failed (exit {child.ExitCode}). Close rapid and check available space and folder permissions, then retry.");
            report("Checking the result…");
            if (action == SetupAction.Uninstall) {
                if (File.Exists(Path.Combine(InstallDirectory, "Rapid.App.exe")) || File.Exists(Path.Combine(InstallDirectory, "Uninstall.exe")))
                    throw new IOException("Some program files could not be removed. Close running copies and try again.");
                if (deleteData && Directory.Exists(DataDirectory)) throw new IOException("Program removal finished, but app-data deletion was incomplete.");
            } else {
                foreach (var name in new[] { "Rapid.App.exe", "Uninstall.exe", "Setup.exe", "Maintenance.exe", "cli/rapid.exe", "cli/clisyntax.md" })
                    if (!File.Exists(Path.Combine(InstallDirectory, name))) throw new IOException("Setup did not produce the expected file: " + name);
            }
        } finally { try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
