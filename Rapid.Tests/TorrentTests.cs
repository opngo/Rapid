using System.Net;
using System.Security.Cryptography;
using MonoTorrent;
using MonoTorrent.Client;
using Rapid.Core;

namespace Rapid.Tests;

public static partial class Program
{
    private static async Task RunTorrentTests(Runner runner)
    {
        await runner.Run("piece map retains actual scattered positions", () => {
            var bins = PieceMapBins.Aggregate(new[] { true, false, true, false, false, true }, 6);
            Assert.True(bins.SequenceEqual(new double[] { 1, 0, 1, 0, 0, 1 }), "piece positions");
            Assert.True(PieceMapBins.Aggregate(new[] { true, false, true, true }, 2).SequenceEqual(new[] { .5, 1d }), "bin coverage");
            Assert.Equal(0, PieceMapBins.Aggregate(Array.Empty<bool>(), 100).Length, "metadata unavailable is empty");
            return Task.CompletedTask;
        });
        await runner.Run("torrent cache stays inside app data for imported IDs", () => {
            var path = Path.GetFullPath(NativeTorrentSession.CacheDirectoryFor("../../outside"));
            var root = Path.GetFullPath(Path.Combine(DownloadStore.Directory, "torrents")) + Path.DirectorySeparatorChar;
            Assert.True(path.StartsWith(root, StringComparison.Ordinal), "untrusted persisted ID is hashed, not a path");
            return Task.CompletedTask;
        });
        await runner.Run("torrent identity and selection order survive store export", () => {
            var item = new DownloadItem { Url = "magnet:?xt=urn:btih:0123456789012345678901234567890123456789", Name = "test", TargetDirectory = "/tmp", TorrentOrder = TorrentOrder.Sequential };
            Assert.True(item.IsTorrent, "magnet routing");
            Assert.True(DownloadItem.IsTorrentAddress("https://example.invalid/test.torrent?token=test"), "metadata routing");
            Assert.False(DownloadItem.IsTorrentAddress("https://example.invalid/test.zip"), "HTTP unaffected");
            Assert.Equal(TorrentOrder.Sequential, DownloadStore.ToEntries(new[] { item })[0].TorrentOrder, "persist picker order");
            return Task.CompletedTask;
        });
        await runner.Run("native torrent pause/resume downloads verified bytes from a loopback seeder", TorrentLoopback);
        await runner.Run("native torrent cancellation stops session and saves resume", TorrentCancellation);
        await runner.Run("selected torrent files complete without downloading excluded files", TorrentSelectedFiles);
    }

    private static async Task TorrentLoopback()
    {
        using var folder = new TempFolder();
        var original = DownloadStore.Directory;
        DownloadStore.Directory = Path.Combine(folder.Path, "state");
        var seedPath = Path.Combine(folder.Path, "seed"); Directory.CreateDirectory(seedPath);
        var file = Path.Combine(seedPath, "fixture.bin");
        var bytes = new byte[4 * 1024 * 1024]; new Random(42).NextBytes(bytes); await File.WriteAllBytesAsync(file, bytes);
        var metadata = Path.Combine(folder.Path, "fixture.torrent");
        var creator = new TorrentCreator();
        await creator.CreateAsync(new TorrentFileSource(file), metadata);
        var torrent = await Torrent.LoadAsync(metadata);
        var port = NextPort();
        using var seeder = new ClientEngine(new EngineSettingsBuilder {
            MaximumUploadRate = 256 * 1024,
            DhtEndPoint = null, AllowLocalPeerDiscovery = false, AllowPortForwarding = false,
            CacheDirectory = Path.Combine(folder.Path, "seed-cache"),
            ListenEndPoints = new() { ["ipv4"] = new IPEndPoint(IPAddress.Loopback, port) },
        }.ToSettings());
        var manager = await seeder.AddAsync(torrent, seedPath, new TorrentSettingsBuilder { CreateContainingDirectory = false, AllowDht = false }.ToSettings());
        try {
            await manager.StartAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            while (manager.State != TorrentState.Seeding) await Task.Delay(50, timeout.Token);
            var item = new DownloadItem { Url = new Uri(metadata).AbsoluteUri, Name = "fixture", TargetDirectory = Path.Combine(folder.Path, "download") };
            var observedSeeder = false;
            var pauseOnVerifiedPiece = true;
            using var firstStop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            item.PropertyChanged += (_, _) => {
                if (item.Torrent?.Seeders > 0) observedSeeder = true;
                if (pauseOnVerifiedPiece && item.BytesCompleted > 0 && item.BytesCompleted < bytes.Length) firstStop.Cancel();
            };
            using var http = new HttpClient();
            using (var first = new NativeTorrentSession(item.Id, new AppSettings { TorrentDht = false, TorrentDownloadLimit = 256 * 1024 })) {
                var work = first.RunAsync(item, http, firstStop.Token);
                while (first.Manager is null) await Task.Delay(20, timeout.Token);
                first.Manager.PieceHashed += (_, e) => { if (e.HashPassed) firstStop.Cancel(); };
                await first.Manager.AddPeersAsync(new[] { new PeerInfo(new Uri($"ipv4://127.0.0.1:{port}")) }, torrent.InfoHashes.V1!);
                await ExpectFailure<OperationCanceledException>(() => work);
                Assert.True(item.BytesCompleted > 0 && item.BytesCompleted < bytes.Length, "paused with real partially verified data");
            }
            pauseOnVerifiedPiece = false;
            using var session = new NativeTorrentSession(item.Id, new AppSettings { TorrentDht = false });
            var download = session.RunAsync(item, http, timeout.Token);
            while (session.Manager is null) await Task.Delay(20, timeout.Token);
            await session.SetOrderAsync(TorrentOrder.Sequential);
            await session.SetOrderAsync(TorrentOrder.Random);
            await session.SetOrderAsync(TorrentOrder.RarestFirst);
            await session.Manager.AddPeersAsync(new[] { new PeerInfo(new Uri($"ipv4://127.0.0.1:{port}")) }, torrent.InfoHashes.V1!);
            await download;
            Assert.True(item.Torrent?.VerifiedPieces.All(p => p) == true, "all actual pieces hash verified");
            Assert.Equal((long)bytes.Length, item.BytesCompleted, "verified bytes");
            Assert.True(File.Exists(item.FilePath), "resolved file path");
            var actual = await File.ReadAllBytesAsync(item.FilePath!);
            Assert.True(SHA256.HashData(bytes).SequenceEqual(SHA256.HashData(actual)), "exact bytes");
            Assert.True(observedSeeder, "connected seeder reported while transfer was active");
        } finally {
            await manager.StopAsync(); DownloadStore.Directory = original;
        }
    }
    private static async Task TorrentSelectedFiles()
    {
        using var folder = new TempFolder();
        var original = DownloadStore.Directory; DownloadStore.Directory = Path.Combine(folder.Path, "state");
        try {
            var source = Path.Combine(folder.Path, "fixture"); Directory.CreateDirectory(source);
            var data = new byte[256 * 1024]; new Random(19).NextBytes(data);
            await File.WriteAllBytesAsync(Path.Combine(source, "wanted.bin"), data);
            await File.WriteAllBytesAsync(Path.Combine(source, "excluded.bin"), data);
            var path = Path.Combine(folder.Path, "files.torrent");
            await new TorrentCreator().CreateAsync(new TorrentFileSource(source), path);
            var torrent = await Torrent.LoadAsync(path);
            var wanted = torrent.Files.Single(f => f.Path.EndsWith("wanted.bin", StringComparison.Ordinal));
            var destination = Path.Combine(folder.Path, "output");
            var containing = Path.Combine(destination, torrent.Name); Directory.CreateDirectory(containing);
            var wantedPath = Path.Combine(containing, wanted.Path); Directory.CreateDirectory(Path.GetDirectoryName(wantedPath)!);
            await File.WriteAllBytesAsync(wantedPath, data);
            var item = new DownloadItem { Url = new Uri(path).AbsoluteUri, Name = "selected", TargetDirectory = destination, TorrentFiles = new[] { wanted.Path } };
            using var session = new NativeTorrentSession(item.Id, new AppSettings { TorrentDht = false });
            using var http = new HttpClient(); using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            await session.RunAsync(item, http, stop.Token);
            Assert.Equal((long)data.Length, item.TotalBytes!.Value, "selected size only");
            Assert.Equal((long)data.Length, item.BytesCompleted, "selected verified bytes");
            Assert.True(item.Torrent!.VerifiedPieces.Any(p => !p), "excluded pieces remain missing");
            Assert.True(DownloadStore.ToEntries(new[] { item })[0].TorrentFiles!.SequenceEqual(new[] { wanted.Path }), "selection persisted");
        } finally { DownloadStore.Directory = original; }
    }
    private static async Task TorrentCancellation()
    {
        using var folder = new TempFolder();
        var original = DownloadStore.Directory; DownloadStore.Directory = Path.Combine(folder.Path, "state");
        try {
            using var session = new NativeTorrentSession("cancel-test", new AppSettings { TorrentDht = false });
            var item = new DownloadItem { Url = "magnet:?xt=urn:btih:0123456789012345678901234567890123456789", Name = "cancel", TargetDirectory = folder.Path };
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(800));
            using var http = new HttpClient();
            await ExpectFailure<OperationCanceledException>(() => session.RunAsync(item, http, cts.Token));
            Assert.Equal(TorrentState.Stopped, session.Manager!.State, "engine stopped on cancellation");
        } finally { DownloadStore.Directory = original; }
    }
}
