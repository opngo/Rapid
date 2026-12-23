namespace Rapid.Core;

/// <summary>Honest, inexpensive inspector values, including retained completed-transfer metadata.</summary>
public static class InspectorFacts
{
    public static IReadOnlyList<KeyValuePair<string, string>> Activity(DownloadItem item)
    {
        var rows = new List<KeyValuePair<string, string>>();
        void Add(string label, string? value) { if (!string.IsNullOrWhiteSpace(value)) rows.Add(new(label, value)); }
        Add("State", item.StatusLabel);
        Add("Progress", item.IsComplete ? "100% · Completed" : item.PercentText);
        Add("Total size", item.TotalBytes is { } size ? DownloadItem.FormatBytes(size) : "Not reported by source");
        Add("Received", DownloadItem.FormatBytes(item.BytesCompleted));
        Add("Remaining", item.TotalBytes is { } total ? DownloadItem.FormatBytes(Math.Max(0, total - item.BytesCompleted)) : "Unknown");
        Add("Download rate", item.Status == DownloadStatus.Downloading ? item.SpeedText : "Idle · 0 B/s");
        Add("Time remaining", item.Status == DownloadStatus.Downloading && item.BytesPerSecond > 0 && item.TotalBytes is { } length
            ? TimeSpan.FromSeconds(Math.Clamp((length - item.BytesCompleted) / item.BytesPerSecond, 0, TimeSpan.MaxValue.TotalSeconds - 1)).ToString(@"d\.hh\:mm\:ss") : item.IsComplete ? "Finished" : "Not available while idle");
        Add("Engine", item.IsTorrent ? "Native BitTorrent" : item.IsStream ? "Media stream" : item.IsSiteVideo ? "Site video" : "HTTP/FTP transfer");
        Add("Connection limit", item.IsTorrent ? null : $"Up to {item.Connections} · configured maximum, not a live socket count");
        Add("Automatic retries", item.AutoRetries.ToString());
        Add("Added", item.Added.LocalDateTime.ToString("f"));
        Add("Completed", item.CompletedAt?.LocalDateTime.ToString("f") ?? (item.IsComplete ? "Completion timestamp not recorded" : null));
        Add("Last error", item.Error);
        Add("Saved path", item.ResolvedPath);
        Add("History", item.IsComplete ? "Transfer complete. File properties remain available in General; historic speeds before opening this inspector were not recorded." : "History records measured samples while its page is visible; no invented past activity.");
        return rows;
    }
}
