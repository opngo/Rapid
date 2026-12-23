using System.Net;
using MonoTorrent;
using MonoTorrent.Client;
using MonoTorrent.PiecePicking;

namespace Rapid.Core;

public enum TorrentOrder { RarestFirst, Sequential, Random }
public sealed record TorrentPeer(string Address, string Client, bool Seeder, long DownloadRate, long UploadRate);
public sealed record TorrentSnapshot(string State, bool[] VerifiedPieces, long Size, int PieceLength,
    int Seeders, int Leechers, int AvailablePeers, long Downloaded, long Uploaded,
    long ProtocolReceived, long ProtocolSent, int OutstandingBlocks, int HashFailures,
    string[] Trackers, TorrentPeer[] Peers, string[] Files)
{
    public static TorrentSnapshot Empty { get; } = new("Waiting for metadata", [], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, [], [], []);
}

/// <summary>In-process MonoTorrent session. No daemon, qBittorrent or non-WinUI UI.
/// Stops after completion (no unattended seeding). Each session owns its sockets and cache.
/// Snapshots use the engine's verified bitfield, never a synthesized percentage bitmap.</summary>
internal sealed class NativeTorrentSession : IDisposable
{
    private readonly ClientEngine _engine;
    private TorrentManager? _manager;
    private bool _allowDht;
    private readonly SemaphoreSlim _configuration = new(1, 1);
    private CancellationToken _token;
    internal TorrentManager? Manager => _manager;
    internal static string CacheDirectoryFor(string id) => Path.Combine(DownloadStore.Directory, "torrents",
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id))).ToLowerInvariant());
    public NativeTorrentSession(string id, AppSettings config)
    {
        _allowDht = config.TorrentDht;
        _engine = new ClientEngine(new EngineSettingsBuilder {
            CacheDirectory = CacheDirectoryFor(id),
            AutoSaveLoadFastResume = true, AutoSaveLoadMagnetLinkMetadata = true,
            AutoSaveLoadDhtCache = true, AllowPortForwarding = false,
            DhtEndPoint = config.TorrentDht ? new IPEndPoint(IPAddress.Any, 0) : null,
            AllowLocalPeerDiscovery = false,
            ListenEndPoints = new() { ["ipv4"] = new IPEndPoint(IPAddress.Any, 0) },
            MaximumDownloadRate = Math.Max(0, config.TorrentDownloadLimit),
            MaximumUploadRate = Math.Max(0, config.TorrentUploadLimit),
            MaximumConnections = Math.Clamp(config.TorrentMaxConnections, 5, 500),
        }.ToSettings());
    }
    public async Task RunAsync(DownloadItem item, HttpClient http, CancellationToken ct)
    {
        _token = ct;
        Directory.CreateDirectory(item.TargetDirectory);
        var settings = new TorrentSettingsBuilder { CreateContainingDirectory = true, MaximumConnections = _engine.Settings.MaximumConnections, AllowDht = _allowDht }.ToSettings();
        if (item.Url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            _manager = await _engine.AddAsync(MagnetLink.Parse(item.Url), item.TargetDirectory, settings);
        else {
            var metadata = Path.Combine(CacheDirectoryFor(item.Id), "source.torrent");
            Directory.CreateDirectory(Path.GetDirectoryName(metadata)!);
            if (!File.Exists(metadata)) {
                var uri = new Uri(item.Url);
                if (uri.IsFile) {
                    if (new FileInfo(uri.LocalPath).Length > 32 * 1024 * 1024) throw new IOException("Torrent metadata exceeds 32 MiB.");
                    File.Copy(uri.LocalPath, metadata, true);
                }
                else {
                    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    if (!string.IsNullOrEmpty(item.Cookie)) request.Headers.TryAddWithoutValidation("Cookie", item.Cookie);
                    if (!string.IsNullOrEmpty(item.Referrer)) request.Headers.TryAddWithoutValidation("Referer", item.Referrer);
                    if (!string.IsNullOrEmpty(item.UserAgent)) request.Headers.TryAddWithoutValidation("User-Agent", item.UserAgent);
                    if (item.Headers is not null)
                        foreach (var header in item.Headers) request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                    using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                    response.EnsureSuccessStatusCode();
                    // Bound metadata input; do not buffer arbitrary multi-gigabyte responses.
                    await using var input = await response.Content.ReadAsStreamAsync(ct);
                    await using var output = File.Create(metadata + ".tmp");
                    var buffer = new byte[65536]; long total = 0; int n;
                    while ((n = await input.ReadAsync(buffer, ct)) > 0) {
                        total += n; if (total > 32 * 1024 * 1024) throw new IOException("Torrent metadata exceeds 32 MiB.");
                        await output.WriteAsync(buffer.AsMemory(0, n), ct);
                    }
                }
                if (File.Exists(metadata + ".tmp")) File.Move(metadata + ".tmp", metadata, true);
            }
            _manager = await _engine.AddAsync(metadata, item.TargetDirectory, settings);
        }
        if (item.TorrentFiles is { } requested) {
            if (!_manager.HasMetadata) throw new InvalidOperationException("File selection requires torrent metadata.");
            var selected = requested.ToHashSet(StringComparer.Ordinal);
            if (!_manager.Files.Any(f => selected.Contains(f.Path))) throw new InvalidOperationException("Select at least one torrent file.");
            foreach (var file in _manager.Files)
                await _manager.SetFilePriorityAsync(file, selected.Contains(file.Path) ? Priority.Normal : Priority.DoNotDownload);
        }
        ct.ThrowIfCancellationRequested();
        await SetOrderAsync(item.TorrentOrder);
        await _manager.StartAsync();
        try {
            while (true) {
                ct.ThrowIfCancellationRequested();
                if (_manager.State == TorrentState.Error) throw new IOException(_manager.Error?.ToString() ?? "Torrent engine error.");
                var peers = await _manager.GetPeersAsync();
                var torrent = _manager.Torrent;
                var bits = new bool[_manager.Bitfield.Length];
                for (var i = 0; i < bits.Length; i++) bits[i] = _manager.Bitfield[i];
                item.Torrent = new TorrentSnapshot(_manager.State.ToString(), bits, torrent?.Size ?? 0, torrent?.PieceLength ?? 0,
                    peers.Count(p => p.IsSeeder), peers.Count(p => !p.IsSeeder), _manager.Peers.Available,
                    _manager.Monitor.DataBytesReceived, _manager.Monitor.DataBytesSent,
                    _manager.Monitor.ProtocolBytesReceived, _manager.Monitor.ProtocolBytesSent,
                    await _manager.PieceManager.CurrentRequestCountAsync(), _manager.HashFails,
                    torrent?.AnnounceUrls.SelectMany(t => t).ToArray() ?? [],
                    peers.Select(p => new TorrentPeer(p.Uri.ToString(), p.ClientApp.ToString(), p.IsSeeder, p.Monitor.DownloadRate, p.Monitor.UploadRate)).ToArray(),
                    torrent?.Files.Select(f => f.Path).ToArray() ?? []);
                if (torrent is not null) {
                    item.Name = torrent.Name;
                    item.FilePath = _manager.Files.Count == 1 ? _manager.Files[0].FullPath : _manager.ContainingDirectory;
                    UpdateVerifiedSelection(item, bits);
                }
                item.BytesPerSecond = _manager.Monitor.DownloadRate;
                if (_manager.HasMetadata && _manager.PartialProgress >= 100 && _manager.State is TorrentState.Downloading or TorrentState.Seeding) break;
                await Task.Delay(600, ct);
            }
        } finally {
            await _configuration.WaitAsync();
            try { await _manager.StopAsync(TimeSpan.FromSeconds(8)); } finally { _configuration.Release(); }
            if (_manager.Torrent is { } finalTorrent) {
                var finalBits = new bool[_manager.Bitfield.Length];
                for (var i = 0; i < finalBits.Length; i++) {
                    finalBits[i] = _manager.Bitfield[i];
                }
                UpdateVerifiedSelection(item, finalBits);
                item.Torrent = (item.Torrent ?? TorrentSnapshot.Empty) with { State = _manager.State.ToString(), VerifiedPieces = finalBits,
                    Size = finalTorrent.Size, PieceLength = finalTorrent.PieceLength };
            }
        }
    }
    private void UpdateVerifiedSelection(DownloadItem item, bool[] bits)
    {
        if (_manager?.Torrent is not { } torrent) return;
        long total = 0, verified = 0;
        foreach (var file in _manager.Files.Where(f => f.Priority != Priority.DoNotDownload)) {
            total += file.Length;
            for (var i = file.StartPieceIndex; i <= file.EndPieceIndex && i < bits.Length; i++) {
                if (!bits[i]) continue;
                verified += Math.Max(0, Math.Min(file.OffsetInTorrent + file.Length, ((long)i + 1) * torrent.PieceLength)
                    - Math.Max(file.OffsetInTorrent, (long)i * torrent.PieceLength));
            }
        }
        item.TotalBytes = total; item.BytesCompleted = verified;
    }
    public async Task SetOrderAsync(TorrentOrder order)
    {
        if (_manager is null) return;
        await _configuration.WaitAsync(_token);
        try {
            _token.ThrowIfCancellationRequested();
            var restart = _manager.State != TorrentState.Stopped;
            if (restart) await _manager.StopAsync(TimeSpan.FromSeconds(8));
            _token.ThrowIfCancellationRequested();
            await _manager.ChangePickerAsync(new StandardPieceRequester(new PieceRequesterSettings(
                allowPrioritisation: true, allowRandomised: order != TorrentOrder.Sequential,
                allowRarestFirst: order == TorrentOrder.RarestFirst)));
            if (restart) await _manager.StartAsync();
        } finally { _configuration.Release(); }
    }
    public void Dispose() => _engine.Dispose();
}
