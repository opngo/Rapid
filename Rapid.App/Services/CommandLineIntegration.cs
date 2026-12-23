using Rapid.Core;
namespace Rapid.App.Services;

internal static class CommandLineIntegration
{
    public static string Install()
    {
        var executable = Path.Combine(AppContext.BaseDirectory, "cli", "rapid.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("Headless CLI is not bundled in this app build. Rebuild with Run-Rapid.ps1 / Build-Installer.ps1, or publish Rapid.Cli separately.", executable);
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RapidCommand");
        Directory.CreateDirectory(folder);
        static string Batch(string value) => value.Replace("%", "%%");
        var binary = Batch(executable); var data = Batch(DownloadStore.Directory);
        File.WriteAllText(Path.Combine(folder, "rapid.cmd"), $"@echo off\r\nsetlocal DisableDelayedExpansion\r\nif \"%~1\"==\"\" (\r\n  \"{binary}\" help --data-dir \"{data}\"\r\n) else (\r\n  \"{binary}\" %* --data-dir \"{data}\"\r\n)\r\nexit /b %errorlevel%\r\n");
        var path = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
        if (!path.Split(';').Any(p => string.Equals(p.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
            Environment.SetEnvironmentVariable("Path", path.TrimEnd(';') + ";" + folder, EnvironmentVariableTarget.User);
        return "Installed in " + folder + ". Open a new terminal: rapid get URL / rapid mirror URL / rapid discover URL / rapid list / rapid watch SESSION / rapid resume SESSION. No GUI is required. CLI jobs appear read-only in the app. Reference: cli/clisyntax.md. Reinstall after moving the app or switching data storage.";
    }
}
