using Rapid.Core;
using System.Text.Json;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private FileSystemWatcher? _commandWatcher;
    private void InitializeLocalCommands()
    {
        try {
            var directory = Path.Combine(DownloadStore.Directory, "commands"); Directory.CreateDirectory(directory);
            _commandWatcher = new FileSystemWatcher(directory, "*.request.json") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            void Wake(object? sender, FileSystemEventArgs args) => DispatcherQueue.TryEnqueue(() => _ = ReadLocalCommandsAsync());
            _commandWatcher.Created += Wake; _commandWatcher.Renamed += (_, args) => Wake(null, args);
            _commandWatcher.Error += (_, _) => DispatcherQueue.TryEnqueue(() => _ = ReadLocalCommandsAsync());
            _commandWatcher.EnableRaisingEvents = true;
            Closed += (_, _) => { _commandWatcher?.Dispose(); _commandWatcher = null; };
            _ = ReadLocalCommandsAsync();
        } catch (Exception ex) { App.Log("Command watcher unavailable: " + ex.Message); }
    }
    private bool _readingCommands;
    private async Task ReadLocalCommandsAsync()
    {
        if (_readingCommands) return; _readingCommands = true;
        try {
            var folder = Path.Combine(DownloadStore.Directory, "commands");
            if (!Directory.Exists(folder)) return;
            foreach (var file in Directory.EnumerateFiles(folder, "*.request.json").Take(16)) {
                try {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || new FileInfo(file).Length > 65536) { File.Delete(file); continue; }
                    var request = JsonSerializer.Deserialize<LocalCommand>(await File.ReadAllTextAsync(file));
                    if (request is null) continue;
                    var item = _downloads.Items.FirstOrDefault(i => i.Id == request.Id);
                    object? response = null;
                    switch (request.Command) {
                        case "list": response = _downloads.Items.Select(i => new { i.Id, i.Name, Status = i.Status.ToString(), i.BytesCompleted, i.TotalBytes, i.IsHidden }).ToArray(); break;
                        case "add":
                            if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "ftp" or "magnet")) throw new ArgumentException("Use an HTTP/HTTPS/FTP/magnet URL.");
                            response = new { Id = _downloads.Add(request.Url!).Id }; break;
                        case "pause" when item is not null: _downloads.Pause(item); break;
                        case "resume" when item is not null: _downloads.Resume(item); break;
                        case "hide" when item is not null: item.IsHidden = true; break;
                        case "unhide" when item is not null: item.IsHidden = false; break;
                        case "remove" when item is not null: _downloads.Remove(item, false); break;
                        default: throw new ArgumentException("Unknown command or download ID.");
                    }
                    QueueListRefresh();
                    AtomicFile.WriteAllText(file.Replace(".request.json", ".response.json"), JsonSerializer.Serialize(new { Ok = true, Data = response }));
                } catch (Exception ex) {
                    AtomicFile.WriteAllText(file.Replace(".request.json", ".response.json"), JsonSerializer.Serialize(new { Ok = false, Error = ex.Message }));
                } finally { File.Delete(file); }
            }
        } catch (Exception ex) { App.Log("Local command: " + ex.Message); }
        finally {
            _readingCommands = false;
            try {
                var folder = Path.Combine(DownloadStore.Directory, "commands");
                if (_commandWatcher is not null && Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.request.json").Any())
                    DispatcherQueue.TryEnqueue(() => _ = ReadLocalCommandsAsync());
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
    private sealed record LocalCommand(string Command, string? Id, string? Url);
}
