namespace Rapid.Core;

/// <summary>Export only known completed outputs, never guessed paths or in-progress files.</summary>
public static class FileDragPolicy
{
    public static string NormalizeMode(string? mode) => mode is "Copy" or "Move" or "MoveCtrlCopy" ? mode : "MoveCtrlCopy";
    public static bool ShouldCopy(string? mode, bool controlDown) => NormalizeMode(mode) == "Copy" || NormalizeMode(mode) == "MoveCtrlCopy" && controlDown;
    public static string[] GetPaths(IEnumerable<DownloadItem> items)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items) {
            if (item.IsExternal || !item.IsComplete || item.Cancellation is not null || string.IsNullOrWhiteSpace(item.FilePath))
                throw new InvalidOperationException("Drag only completed downloads with a recorded output path. Select completed rows separately.");
            string path;
            try { path = Path.GetFullPath(item.FilePath); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { throw new InvalidOperationException("A selected download has an invalid saved path."); }
            if (!File.Exists(path) && !Directory.Exists(path)) throw new InvalidOperationException("A selected file or folder is missing. It may have been moved outside Rapid.");
            paths.Add(path);
            if (paths.Count > 256) throw new InvalidOperationException("Drag up to 256 files or folders at once.");
        }
        return paths.ToArray();
    }
}
