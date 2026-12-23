namespace Rapid.Core;

public sealed record TransferSample(DateTimeOffset Time, double? Progress, double DownloadRate, double? UploadRate, double? LogicalWriteRate);

/// <summary>Bounded in-memory, per-inspector history. No fabricated physical disk telemetry.</summary>
public sealed class TransferHistory
{
    private readonly Queue<TransferSample> _samples = new();
    private long? _bytes;
    private DateTimeOffset? _time;
    public const int Capacity = 3600;
    public void Add(DateTimeOffset time, double? progress, double downloadRate, double? uploadRate, long? committedBytes)
    {
        if (_time is { } last && time <= last) return;
        double? writes = committedBytes is { } current && _bytes is { } previous && current >= previous && _time is { } prior
            ? (current - previous) / (time - prior).TotalSeconds : null;
        _samples.Enqueue(new TransferSample(time, progress is { } p && double.IsFinite(p) ? Math.Clamp(p, 0, 100) : null,
            double.IsFinite(downloadRate) ? Math.Max(0, downloadRate) : 0, uploadRate is { } u && double.IsFinite(u) ? Math.Max(0, u) : null, writes));
        _bytes = committedBytes; _time = time;
        while (_samples.Count > Capacity) _samples.Dequeue();
    }
    public TransferSample[] Since(DateTimeOffset since) => _samples.Where(s => s.Time >= since).ToArray();
}
