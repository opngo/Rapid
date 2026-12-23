using System.Text;
namespace Rapid.Core;

public sealed record TransferEvent(DateTimeOffset Time, string Message);
public sealed record HttpTransferFacts(DateTimeOffset ObservedAt, string Origin, bool SupportsRanges, bool CanSegment, bool HasValidator, long? Length, DateTimeOffset? LastModified, bool Mirror);

/// <summary>Support-safe report: no paths, filenames, URLs, query strings, headers, cookies or errors.</summary>
public static class TransferDiagnostics
{
    public static string Report(DownloadItem item)
    {
        var text = new StringBuilder("Rapid transfer diagnostics (redacted)\n");
        text.AppendLine($"State: {item.Status}\nEngine: {(item.IsTorrent ? "Native torrent" : item.IsSiteVideo ? "Site video" : item.IsStream ? "Stream" : "HTTP/FTP")}\nReceived bytes: {item.BytesCompleted}\nTotal bytes: {item.TotalBytes?.ToString() ?? "unknown"}\nConfigured connection maximum: {item.Connections}\nPer-file limit bytes/s (HTTP/FTP): {item.SpeedLimitBytesPerSecond}\nAutomatic retries: {item.AutoRetries}\nHTTP failure code: {item.FailureStatus?.ToString() ?? "none recorded"}");
        if (item.HttpFacts is { } facts) text.AppendLine($"Metadata observed: {facts.ObservedAt:O}\nByte ranges: {facts.SupportsRanges}\nSegmentable: {facts.CanSegment}\nResume validator present: {facts.HasValidator}\nMirror route: {facts.Mirror}\nLast-Modified: {facts.LastModified?.ToString("O") ?? "not reported"}");
        else text.AppendLine("No HTTP metadata observed in this session.");
        text.AppendLine("Paths, source addresses, header values, credentials, raw errors and file content intentionally omitted.");
        return text.ToString();
    }
}
