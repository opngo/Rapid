using System.Diagnostics;

namespace Rapid.Core;

/// <summary>
/// Coalesces short socket/TLS reads before disk writes. Uses the caller's existing pooled
/// buffer: no extra arrays, queue, background task or per-chunk allocation. At most one
/// buffer is uncommitted, preserving range ownership and resume accounting.
/// </summary>
internal static class TransferBuffer
{
    // Stop coalescing after a short interval so slow sources still report progress.
    // An individual read remains governed by the normal inactivity timeout.
    private static readonly TimeSpan CoalesceBudget = TimeSpan.FromMilliseconds(16);

    internal static async ValueTask<int> ReadChunkAsync(Stream source, Memory<byte> destination,
        CancellationTokenSource stall, TimeSpan inactivityTimeout)
    {
        if (destination.IsEmpty) return 0;
        var started = Stopwatch.GetTimestamp();
        var used = 0;
        do
        {
            stall.Token.ThrowIfCancellationRequested();
            // Every successful fragment resets inactivity, not the whole batched write.
            stall.CancelAfter(inactivityTimeout);
            int read;
            try { read = await source.ReadAsync(destination[used..], stall.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (used > 0 && stall.IsCancellationRequested)
            {
                // Commit bytes already received before surfacing inactivity on the next
                // read. Otherwise a source that stalls after each burst could repeatedly
                // retry the same offset without ever making durable progress. Caller
                // cancellation still prevents the disk write through its separate token.
                return used;
            }
            if (read == 0) break;
            used += read;
        }
        while (used < destination.Length && Stopwatch.GetElapsedTime(started) < CoalesceBudget);
        return used;
    }
}
