using System.Diagnostics;
using Rapid.Core;

namespace Rapid.Tests;

public static partial class Program
{
    private static async Task RunTransferEfficiencyTests(Runner runner)
    {
        await runner.Run("coalesces fragmented reads without losing bytes", CoalescesFragments);
        await runner.Run("coalescing respects range boundaries and EOF", CoalescingBoundaries);
        await runner.Run("coalescing cancels and retains inactivity protection", CoalescingCancellation);
        await runner.Run("commits partial chunks before retrying a stalled source", CoalescingPartialStall);
        await runner.Run("unlimited limiter still observes cancellation", UnlimitedCancellation);
    }

    private sealed class FragmentedStream(byte[] data, int fragmentSize) : MemoryStream(data, writable: false)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
            => base.ReadAsync(buffer[..Math.Min(buffer.Length, fragmentSize)], ct);
    }

    private static async Task CoalescesFragments()
    {
        var data = new byte[4 * 1024 * 1024 + 19];
        new Random(140).NextBytes(data);
        using var source = new FragmentedStream(data, 4096);
        using var target = new MemoryStream();
        using var stall = new CancellationTokenSource();
        var buffer = new byte[128 * 1024];
        var writes = 0;
        var clock = Stopwatch.StartNew();
        int count;
        while ((count = await TransferBuffer.ReadChunkAsync(source, buffer, stall, TimeSpan.FromSeconds(30))) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, count));
            writes++;
        }
        if (!data.AsSpan().SequenceEqual(target.ToArray())) throw new Exception("Coalesced bytes differ.");
        // Allow scheduler pauses; the exact theoretical count is 33 vs 1025 unbatched.
        if (writes >= 256) throw new Exception($"Coalescing did not reduce writes: {writes}");
        Console.WriteLine($"  Fragmented 4 MiB fixture: {writes} writes vs 1025 unbatched; {clock.Elapsed.TotalMilliseconds:0.0} ms (synthetic, not an internet speed claim).");
    }

    private static async Task CoalescingBoundaries()
    {
        var data = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
        using var source = new FragmentedStream(data, 7);
        using var stall = new CancellationTokenSource();
        var buffer = new byte[300];
        var read = await TransferBuffer.ReadChunkAsync(source, buffer.AsMemory(0, 73), stall, TimeSpan.FromSeconds(2));
        if (read != 73 || source.Position != 73 || !buffer.AsSpan(0, 73).SequenceEqual(data.AsSpan(0, 73)))
            throw new Exception("Read crossed its assigned range.");
        read = await TransferBuffer.ReadChunkAsync(source, buffer, stall, TimeSpan.FromSeconds(2));
        if (read != 127 || !buffer.AsSpan(0, 127).SequenceEqual(data.AsSpan(73))) throw new Exception("Short EOF lost bytes.");
        if (await TransferBuffer.ReadChunkAsync(source, buffer, stall, TimeSpan.FromSeconds(2)) != 0)
            throw new Exception("EOF was not preserved.");
    }

    private sealed class StalledStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { await Task.Delay(Timeout.Infinite, ct); return 0; }
    }

    private static async Task CoalescingCancellation()
    {
        using var source = new StalledStream();
        using var stall = new CancellationTokenSource();
        try {
            await TransferBuffer.ReadChunkAsync(source, new byte[100], stall, TimeSpan.FromMilliseconds(30));
            throw new Exception("Stall timeout was ignored.");
        } catch (OperationCanceledException) when (stall.IsCancellationRequested) { }
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        try {
            await TransferBuffer.ReadChunkAsync(source, new byte[100], cancelled, TimeSpan.FromSeconds(30));
            throw new Exception("Cancellation was ignored.");
        } catch (OperationCanceledException) when (cancelled.IsCancellationRequested) { }
    }

    private sealed class BurstThenStallStream : MemoryStream
    {
        private bool _sent;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (!_sent) { _sent = true; buffer.Span[..17].Fill(42); return 17; }
            await Task.Delay(Timeout.Infinite, ct); return 0;
        }
    }
    private static async Task CoalescingPartialStall()
    {
        using var source = new BurstThenStallStream();
        using var stall = new CancellationTokenSource();
        var buffer = new byte[128];
        var count = await TransferBuffer.ReadChunkAsync(source, buffer, stall, TimeSpan.FromMilliseconds(25));
        if (count != 17 || buffer[16] != 42) throw new Exception("Received bytes were discarded on stall.");
        try {
            await TransferBuffer.ReadChunkAsync(source, buffer, stall, TimeSpan.FromSeconds(10));
            throw new Exception("The pending stall was not surfaced.");
        } catch (OperationCanceledException) when (stall.IsCancellationRequested) { }
    }

    private static async Task UnlimitedCancellation()
    {
        var limiter = new BandwidthLimiter();
        await limiter.ThrottleAsync(128 * 1024, CancellationToken.None);
        try {
            await limiter.ThrottleAsync(128 * 1024, new CancellationToken(true));
            throw new Exception("Unlimited fast path ignored cancellation.");
        } catch (OperationCanceledException) { }
    }
}
