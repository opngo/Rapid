using Rapid.Core;
using System.Diagnostics;
using System.Text.Json;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunInspectorUpgradeTests(Runner runner)
    {
        await runner.Run("per-file cap composes with global and stays mutable", async () => {
            var global = new BandwidthLimiter(100_000); var file = new BandwidthLimiter(200_000);
            var limiter = new HierarchicalBandwidthLimiter(global, file);
            Assert.Equal(100_000L, limiter.LimitBytesPerSecond, "stricter global cap wins");
            file.SetLimit(50_000); Assert.Equal(50_000L, limiter.LimitBytesPerSecond, "file cap applies live");
            global.SetLimit(0); Assert.Equal(50_000L, limiter.LimitBytesPerSecond, "unlimited global does not bypass file");
            file.SetLimit(0); Assert.Equal(0L, limiter.LimitBytesPerSecond, "both unlimited");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel(); var cancelled = false;
            try { await limiter.ThrottleAsync(100, cancellation.Token); } catch (OperationCanceledException) { cancelled = true; }
            Assert.True(cancelled, "unlimited composition still honors cancellation");
        });
        await runner.Run("composed limiter actually paces repeated byte reservations", async () => {
            var limiter = new HierarchicalBandwidthLimiter(new BandwidthLimiter(), new BandwidthLimiter(10_000));
            var clock = Stopwatch.StartNew();
            await limiter.ThrottleAsync(1000, default); await limiter.ThrottleAsync(1000, default);
            Assert.True(clock.ElapsedMilliseconds >= 50, "second chunk is paced, not just a display setting");
        });
        await runner.Run("per-file caps persist and legacy entries remain unlimited", () => {
            using var folder = new TempFolder(); var original = DownloadStore.Directory;
            try {
                DownloadStore.Directory = folder.Path;
                var service = new DownloadService(new AppSettings { StartAutomatically = false });
                var item = service.Add("https://example.test/file", service.OptionsFromSettings(false));
                service.SetItemSpeedLimit(item, 32768);
                var loaded = new DownloadService(new AppSettings()); loaded.Restore();
                Assert.Equal(32768L, loaded.Items.Single().SpeedLimitBytesPerSecond, "saved file cap");
                Assert.Equal(0L, JsonSerializer.Deserialize<DownloadStore.Entry>("{}")!.SpeedLimitBytesPerSecond, "old entry unlimited");
                loaded.Items.Single().SpeedLimitBytesPerSecond = -1;
                Assert.Equal(0L, loaded.Items.Single().SpeedLimitBytesPerSecond, "negative input bounded");
            } finally { DownloadStore.Directory = original; }
            return Task.CompletedTask;
        });
        await runner.Run("unsupported engines cannot pretend a per-file native cap was applied", () => {
            var service = new DownloadService(new AppSettings { StartAutomatically = false });
            foreach (var item in new[] {
                new DownloadItem { Url = "https://example.test/watch", TargetDirectory = ".", IsSiteVideo = true },
                new DownloadItem { Url = "magnet:?xt=urn:btih:123", TargetDirectory = "." },
                new DownloadItem { Url = "https://example.test/list", TargetDirectory = ".", IsStream = true } }) {
                var rejected = false; try { service.SetItemSpeedLimit(item, 1024); } catch (NotSupportedException) { rejected = true; }
                Assert.True(rejected && item.SpeedLimitBytesPerSecond == 0, "explicit unsupported-engine rejection");
            }
            return Task.CompletedTask;
        });
        await runner.Run("activity events are bounded and do not record progress floods", () => {
            var item = new DownloadItem { Url = "https://example.test/file", TargetDirectory = "." };
            for (var i = 0; i < 1000; i++) item.BytesCompleted = i;
            Assert.Equal(0, item.ActivityEvents.Length, "no event on each byte counter");
            for (var i = 0; i < 300; i++) item.RecordEvent("Event " + i);
            Assert.Equal(DownloadItem.ActivityCapacity, item.ActivityEvents.Length, "bounded retention");
            Assert.Equal("Event 299", item.ActivityEvents[^1].Message, "newest retained");
            item.Status = DownloadStatus.Complete;
            Assert.Equal("State changed to Complete", item.ActivityEvents[^1].Message, "real terminal transition");
            return Task.CompletedTask;
        });
        await runner.Run("diagnostic exports omit sensitive addresses paths headers and errors", () => {
            var item = new DownloadItem { Url = "https://user:password@private.test/path?token=SECRET", TargetDirectory = "/private/user",
                Name = "PRIVATE-NAME", Cookie = "COOKIE-SECRET", Error = "SECRET error URL", Headers = new Dictionary<string,string> { ["Authorization"] = "AUTH-SECRET" },
                HttpFacts = new HttpTransferFacts(DateTimeOffset.UtcNow, "https://PRIVATE-ORIGIN", true, true, true, 5000, null, false) };
            var report = TransferDiagnostics.Report(item);
            foreach (var secret in new[] { "SECRET", "PRIVATE-NAME", "private.test", "/private/user", "PRIVATE-ORIGIN", "password" }) Assert.False(report.Contains(secret), "sensitive value omitted: " + secret);
            Assert.True(report.Contains("Byte ranges: True") && report.Contains("Resume validator present: True"), "useful facts remain");
            return Task.CompletedTask;
        });
        await runner.Run("session-only events and metadata are not added to persisted download entries", () => {
            var item = new DownloadItem { Url = "https://example.test/a", TargetDirectory = ".", HttpFacts = new HttpTransferFacts(DateTimeOffset.UtcNow, "https://SESSION-ONLY", false, false, false, null, null, false) };
            item.RecordEvent("SESSION-EVENT");
            var json = JsonSerializer.Serialize(DownloadStore.ToEntries(new[] { item }));
            Assert.False(json.Contains("SESSION-ONLY") || json.Contains("SESSION-EVENT"), "no telemetry growth or stale metadata persistence");
            return Task.CompletedTask;
        });
        await runner.Run("HTTP segment observations are real bounded immutable range values", async () => {
            using var folder = new TempFolder();
            const long size = 4 * 1024 * 1024;
            await using var server = await TestServer.StartAsync(NextPort(), size, "--throttle", "500000");
            using var client = SegmentedDownloader.CreateDefaultClient();
            var engine = new SegmentedDownloader(client);
            var observed = new List<ProgressSnapshot>();
            var progress = new InlineInspectorProgress(p => observed.Add(p));
            await engine.DownloadAsync(new DownloadRequest { Url = server.Url("ranges.bin"), TargetDirectory = folder.Path, Connections = 2, Adaptive = false }, progress);
            Assert.True(observed.Any(p => p.Segments.Length >= 2), "real range snapshots reported");
            foreach (var sample in observed.Where(p => p.Segments.Length > 0)) {
                Assert.True(sample.ActiveConnections >= 0 && sample.ActiveConnections <= 2, "actual socket count bounded");
                foreach (var range in sample.Segments) Assert.True(range.Start >= 0 && range.End < size && range.Completed >= 0 && range.Completed <= range.End - range.Start + 1, "snapshot values internally bounded");
            }
            var first = observed.First(p => p.Segments.Length > 0).Segments;
            Assert.True(first.Sum(r => r.Completed) < size, "earlier snapshot not mutated to final counters");
        });
        await runner.Run("service records real HTTP range metadata without a Details probe", async () => {
            using var folder = new TempFolder(); var original = DownloadStore.Directory; DownloadStore.Directory = Path.Combine(folder.Path, "data");
            try {
                await using var server = await TestServer.StartAsync(NextPort(), 256 * 1024);
                using var context = new SerialSynchronizationContext();
                var done = new TaskCompletionSource<DownloadItem>(TaskCreationOptions.RunContinuationsAsynchronously);
                await context.InvokeAsync(() => {
                    var service = new DownloadService(new AppSettings(), context);
                    service.Completed += item => done.TrySetResult(item);
                    service.Failed += item => done.TrySetException(new Exception(item.Error));
                    service.Add(server.Url("metadata.bin").ToString(), new DownloadOptions { Directory = folder.Path, Connections = 1 });
                });
                var item = await done.Task.WaitAsync(TimeSpan.FromSeconds(15));
                Assert.True(item.HttpFacts is { SupportsRanges: true, Length: 262144 }, "observed metadata from actual transfer");
                Assert.True(item.ActivityEvents.Any(e => e.Message == "HTTP metadata received"), "metadata event recorded");
                Assert.Equal(DownloadStatus.Complete, item.Status, "transfer unaffected");
            } finally { DownloadStore.Directory = original; }
        });
    }
    private sealed class InlineInspectorProgress(Action<ProgressSnapshot> report) : IProgress<ProgressSnapshot> { public void Report(ProgressSnapshot value) => report(value); }
}
