using System.Text.Json;

namespace Rapid.Core;

/// <summary>Restart-bound storage migration; source is retained and prior destination backed up.</summary>
public static class PortableStorage
{
    public static bool IsPortable => File.Exists(Path.Combine(AppContext.BaseDirectory, "rapid.portable"));
    public static void Schedule(bool portable)
    {
        var target = portable ? Path.Combine(AppContext.BaseDirectory, "RapidData")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rapid");
        AtomicFile.WriteAllText(Path.Combine(AppContext.BaseDirectory, "rapid-storage.pending.json"), JsonSerializer.Serialize(new Migration(DownloadStore.Directory, target, portable)));
    }
    public static void Initialize()
    {
        var pending = Path.Combine(AppContext.BaseDirectory, "rapid-storage.pending.json");
        var marker = Path.Combine(AppContext.BaseDirectory, "rapid.portable");
        if (File.Exists(pending)) {
            var migration = JsonSerializer.Deserialize<Migration>(File.ReadAllText(pending)) ?? throw new IOException("Invalid storage migration.");
            CopyForMigration(migration.Source, migration.Target);
            if (migration.Portable) AtomicFile.WriteAllText(marker, "RapidData"); else File.Delete(marker);
            File.Delete(pending);
        }
        if (File.Exists(marker)) DownloadStore.Directory = Path.Combine(AppContext.BaseDirectory, "RapidData");
    }
    public static void CopyForMigration(string source, string target)
    {
        source = Path.GetFullPath(source); target = Path.GetFullPath(target);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (source.Equals(target, comparison)) return;
        if (source.StartsWith(target + Path.DirectorySeparatorChar, comparison) || target.StartsWith(source + Path.DirectorySeparatorChar, comparison))
            throw new IOException("Storage locations must not be nested.");
        var staged = target + ".migrating-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staged);
        try {
            if (Directory.Exists(source)) Copy(source, staged);
            if (Directory.Exists(target)) Directory.Move(target, target + ".backup-" + Guid.NewGuid().ToString("N"));
            Directory.Move(staged, target);
        } finally { if (Directory.Exists(staged)) Directory.Delete(staged, true); }
        static void Copy(string from, string to) {
            if ((File.GetAttributes(from) & FileAttributes.ReparsePoint) != 0) throw new IOException("Storage migration does not follow links.");
            foreach (var file in Directory.EnumerateFiles(from)) {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
            foreach (var directory in Directory.EnumerateDirectories(from)) {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 || Path.GetFileName(directory) == "commands") continue;
                var next = Path.Combine(to, Path.GetFileName(directory)); Directory.CreateDirectory(next); Copy(directory, next);
            }
        }
    }
    public sealed record Migration(string Source, string Target, bool Portable);
}
