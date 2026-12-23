using System.Text.Json;

namespace Rapid.Core;

/// <summary>Per-session journals. CLI never writes the GUI's downloads.json.</summary>
public sealed class CliSessionSnapshot
{
    public int Version { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Mode { get; set; } = "get";
    public string OutputRoot { get; set; } = "";
    public DateTimeOffset Updated { get; set; }
    public bool Finished { get; set; }
    public List<CliJobSnapshot> Jobs { get; set; } = [];
    public static string Folder => Path.Combine(DownloadStore.Directory, "cli-sessions");
    public static string ValidateId(string id) => Guid.TryParseExact(id, "N", out var value)
        ? value.ToString("N") : throw new ArgumentException("Use the full 32-character session ID.");
    public static string PathFor(string id) => Path.Combine(Folder, ValidateId(id) + ".session.json");
    public static FileStream Acquire(string id)
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, ValidateId(id) + ".lock");
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Session lock must not be a symbolic link.");
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    public static bool IsLive(string id)
    {
        try { using var lease = Acquire(id); return false; }
        catch (IOException) { return true; }
    }
    public static CliSessionSnapshot? Load(string path)
    {
        try {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (input.Length > 8 * 1024 * 1024) return null;
            var value = JsonSerializer.Deserialize<CliSessionSnapshot>(input);
            return value is { Version: 1, Jobs.Count: <= 2000 } && value.Jobs.All(j => j is not null && j.Entry is not null && j.Entry.Id is { Length: > 0 and <= 128 } && j.Entry.Name is { Length: <= 1024 } && j.Entry.Url is { Length: <= 8192 } && j.Entry.TargetDirectory is not null) && Path.GetFileName(path) == ValidateId(value.Id) + ".session.json" ? value : null;
        } catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException) { return null; }
    }
    public void Save(IEnumerable<DownloadItem> items, bool finished = false)
    {
        var list = items.Where(i => !i.IsExternal).Take(2000).ToArray();
        var entries = DownloadStore.ToEntries(list);
        Jobs = list.Select((item, n) => new CliJobSnapshot { Entry = entries[n], Status = item.Status, BytesPerSecond = double.IsFinite(item.BytesPerSecond) ? Math.Max(0, item.BytesPerSecond) : 0, ProgressOverride = item.ProgressOverride is >= 0 and <= 1 ? item.ProgressOverride : null }).ToList();
        Updated = DateTimeOffset.UtcNow; Finished = finished;
        Directory.CreateDirectory(Folder);
        AtomicFile.WriteAllText(PathFor(Id), JsonSerializer.Serialize(this));
    }
    public static IReadOnlyList<CliSessionSnapshot> ReadAll()
    {
        if (!Directory.Exists(Folder)) return [];
        var result = new List<CliSessionSnapshot>(); var count = 0;
        foreach (var path in Directory.EnumerateFiles(Folder, "*.session.json").OrderByDescending(File.GetLastWriteTimeUtc).Take(64)) {
            if (Load(path) is not { } session) continue;
            var live = !session.Finished && IsLive(session.Id);
            foreach (var job in session.Jobs) {
                if (!live) {
                    job.BytesPerSecond = 0;
                    if (job.Status is DownloadStatus.Downloading or DownloadStatus.Queued) job.Status = DownloadStatus.Paused;
                }
            }
            result.Add(session); count += session.Jobs.Count;
            if (count >= 10000) break;
        }
        return result;
    }
}
public sealed class CliJobSnapshot
{
    public DownloadStore.Entry Entry { get; set; } = new();
    public DownloadStatus Status { get; set; }
    public double BytesPerSecond { get; set; }
    public double? ProgressOverride { get; set; }
}
