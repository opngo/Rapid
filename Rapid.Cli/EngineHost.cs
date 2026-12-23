using Rapid.Core;
namespace Rapid.Cli;

internal sealed class EngineHost : IDisposable
{
    private readonly SerialSynchronizationContext _context = new();
    private readonly CliSessionSnapshot _session;
    private readonly FileStream _lease;
    private readonly FileStream _outputLease;
    private DownloadService _service = null!;
    private bool _disposed;
    private string _note = "Starting native transfer engine";
    public string Note { set => Volatile.Write(ref _note, value); }
    public string Id => _session.Id;
    private EngineHost(CliSessionSnapshot session, FileStream lease, FileStream outputLease) { _session = session; _lease = lease; _outputLease = outputLease; }
    public static async Task<EngineHost> CreateAsync(CliOptions options, string id, string mode, string output, HttpClient? siteClient, bool restore)
    {
        var lease = CliSessionSnapshot.Acquire(id);
        FileStream? outputLease = null; EngineHost? host = null;
        try {
            output = Path.GetFullPath(output);
            for (var dir = new DirectoryInfo(output); dir is not null; dir = dir.Parent)
                if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("CLI output must not contain symbolic links or junctions.");
            Directory.CreateDirectory(output);
            var lockPath = Path.Combine(output, ".rapid-cli.lock");
            if (File.Exists(lockPath) && File.GetAttributes(lockPath).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Output lock must not be a symbolic link.");
            outputLease = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var session = new CliSessionSnapshot { Id = id, Mode = mode, OutputRoot = output };
            host = new(session, lease, outputLease);
            await host._context.InvokeAsync(() => {
                var settings = AppSettings.Load();
                // CLI applies no finish actions, schedules or startup resume. It never saves GUI settings.
                settings.AutoRetry = false; settings.ParseArxiv = false; settings.ArxivSource = false; settings.ArxivBibtex = false;
                settings.OverwriteExisting = false; settings.SortByType = false;
                settings.MaxConcurrentDownloads = siteClient is null ? options.Jobs : 1;
                settings.DefaultConnections = siteClient is null ? options.Connections : 1;
                if (siteClient is not null) { settings.MaxRetriesPerSegment = 0; settings.GithubAcceleration = false; settings.HuggingFaceAcceleration = false; settings.UserAgent = "RapidSiteMirror/1.6.9"; }
                if (options.Limit is { } limit) settings.SpeedLimitBytesPerSecond = limit;
                var store = new DownloadStore(Path.Combine(CliSessionSnapshot.Folder, id + ".downloads.json"));
                host._service = new DownloadService(settings, host._context, store, siteClient, nativeHttpOnly: true);
                if (restore) { host._service.Restore(); host._service.ResumeAll(); }
                session.Save(host._service.Items);
            });
            return host;
        } catch { host?._context.Dispose(); outputLease?.Dispose(); lease.Dispose(); throw; }
    }
    public Task QueueAsync(string url, string output, string? name, int connections) => _context.InvokeAsync(() => {
        if (_service.Items.Count >= 2000) throw new InvalidOperationException("Session limit: 2000 files.");
        _service.Add(url, new DownloadOptions { Directory = output, FileName = name, SortByType = false, Connections = connections, StartNow = true });
    });
    public async Task<string> TransferAsync(Uri url, string target, CancellationToken token)
    {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(target)!); dir is not null; dir = dir.Parent)
            if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Mirror output must not contain links or junctions.");
        var item = await _context.InvokeAsync(() => _service.Add(url.AbsoluteUri, new DownloadOptions { Directory = Path.GetDirectoryName(target), FileName = Path.GetFileName(target), SortByType = false, Connections = 1, StartNow = true }));
        while (true) {
            token.ThrowIfCancellationRequested();
            var state = await _context.InvokeAsync(() => (item.Status, item.IsRunning, item.FilePath, item.Error));
            if (!state.IsRunning && state.Status == DownloadStatus.Complete) return state.FilePath ?? throw new IOException("Engine returned no output path.");
            if (!state.IsRunning && state.Status == DownloadStatus.Failed) throw new IOException(state.Error ?? "Site transfer failed.");
            if (!state.IsRunning && state.Status == DownloadStatus.Paused) throw new OperationCanceledException("Site transfer was paused.", token);
            await Task.Delay(100, token);
        }
    }
    public async Task WaitAsync(CancellationToken token)
    {
        while (await _context.InvokeAsync(() => _service.Items.Any(i => i.IsRunning || i.Status == DownloadStatus.Queued))) await Task.Delay(100, token);
    }
    public Task<SessionView> ViewAsync() => _context.InvokeAsync(() => new SessionView(_session.Id, _session.Mode,
        _service.Items.Select(i => new JobView(i.Id, i.Name, i.Status, i.BytesCompleted, i.TotalBytes, i.BytesPerSecond, i.ProgressOverride, i.Error)).ToArray(), Volatile.Read(ref _note)));
    public Task PublishAsync(bool finished = false) => _context.InvokeAsync(() => { _service.Save(); _session.Save(_service.Items, finished); });
    public async Task StopAsync()
    {
        await _context.InvokeAsync(() => _service.SetStartsSuspended(true));
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline && await _context.InvokeAsync(() => _service.Items.Any(i => i.IsRunning))) await Task.Delay(50);
        await PublishAsync(finished: true);
    }
    public void Dispose()
    {
        if (_disposed) return; _disposed = true;
        _context.Dispose(); _outputLease.Dispose(); _lease.Dispose();
    }
}
