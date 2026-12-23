namespace Rapid.Core;

public sealed partial class DownloadService
{
    /// <summary>Called on the service context with an IO snapshot read off-thread.
    /// External rows never enter the local queue, store, retry, restart or delete paths.</summary>
    public void SyncCliSessions(IReadOnlyList<CliSessionSnapshot> sessions)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var existing = Items.Where(i => i.IsExternal).ToDictionary(i => i.Id, StringComparer.Ordinal);
        foreach (var session in sessions)
        foreach (var job in session.Jobs) {
            var entry = job.Entry;
            if (string.IsNullOrEmpty(entry.Id)) continue;
            var id = "cli:" + session.Id + ":" + entry.Id;
            if (!seen.Add(id)) continue;
            if (!existing.TryGetValue(id, out var item)) {
                item = FromEntry(entry, id, session.Id);
                item.RecordEvent("CLI-owned job; use its terminal to control it. Session " + session.Id);
                Items.Add(item);
            }
            item.Name = entry.Name; item.FilePath = entry.FilePath;
            item.BytesCompleted = Math.Max(0, entry.BytesCompleted); item.TotalBytes = entry.TotalBytes;
            item.BytesPerSecond = double.IsFinite(job.BytesPerSecond) ? Math.Max(0, job.BytesPerSecond) : 0;
            item.ProgressOverride = job.ProgressOverride is >= 0 and <= 1 ? job.ProgressOverride : null;
            item.Error = entry.Error; item.CompletedAt = entry.CompletedAt;
            item.Status = job.Status;
            // This flag describes local workers only. A projected CLI job has none here.
            item.IsRunning = false;
        }
        for (var index = Items.Count - 1; index >= 0; index--)
            if (Items[index].IsExternal && !seen.Contains(Items[index].Id)) Items.RemoveAt(index);
    }
}
