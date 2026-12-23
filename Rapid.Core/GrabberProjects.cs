using System.Text.Json;

namespace Rapid.Core;

public sealed record GrabberProject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New project";
    public string StartUrl { get; set; } = "";
    public string Extensions { get; set; } = "pdf,zip";
    public int MaxPages { get; set; } = 10;
    public int MaxDepth { get; set; } = 1;
    public bool Enabled { get; set; }
    public DateTimeOffset NextRun { get; set; } = DateTimeOffset.UtcNow.AddHours(1);
    public int RepeatMinutes { get; set; }
    public DateTimeOffset? StopAfter { get; set; }
    public DateTimeOffset? LastStarted { get; set; }
    public DateTimeOffset? LastFinished { get; set; }
    public string Status { get; set; } = "Not run";
    public string[] Pending { get; set; } = [];
    public string[] Reviewed { get; set; } = [];
}

/// <summary>Durable discovery schedules, not automatic download authorization. One run at a time.</summary>
public sealed class GrabberProjects : IDisposable
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Func<SiteExplorerOptions, CancellationToken, Task<SiteExplorerResult>> _discover;
    private List<GrabberProject> _projects;
    private bool _running;
    private CancellationTokenSource? _active;
    public string? LoadWarning { get; }
    public GrabberProjects(string? path = null, Func<SiteExplorerOptions, CancellationToken, Task<SiteExplorerResult>>? discover = null)
    {
        _path = path ?? Path.Combine(DownloadStore.Directory, "grabber-projects.json");
        _discover = discover ?? ((options, token) => Task.Run(() => SiteExplorer.DiscoverAsync(options, token: token), token));
        try {
            if (File.Exists(_path) && new FileInfo(_path).Length > 8 * 1024 * 1024) throw new InvalidDataException("Project file exceeds limit.");
            _projects = File.Exists(_path) ? JsonSerializer.Deserialize<List<GrabberProject>>(File.ReadAllText(_path)) ?? [] : [];
            if (_projects.Count > 20 || _projects.Select(p => p?.Id).Distinct().Count() != _projects.Count) throw new InvalidDataException("Invalid project list.");
            foreach (var p in _projects) { if (p is null) throw new ArgumentException("Null project."); Validate(p); if (p.Status == "Running") p.Status = "Previous run interrupted; next scheduled run retained"; }
        } catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException) {
            // Never replace malformed user data with an empty list silently.
            _projects = []; LoadWarning = "Project data could not be loaded. Scheduling and edits are disabled; preserve and repair grabber-projects.json.";
        }
    }
    private static GrabberProject Clone(GrabberProject p) => p with { Pending = [.. p.Pending], Reviewed = [.. p.Reviewed] };
    public async Task<GrabberProject[]> SnapshotAsync()
    {
        await _gate.WaitAsync(); try { return _projects.Select(Clone).ToArray(); } finally { _gate.Release(); }
    }
    public async Task SaveProjectAsync(GrabberProject project)
    {
        Validate(project); await _gate.WaitAsync();
        try {
            Writable(); if (_running) throw new InvalidOperationException("Wait for the active discovery to finish before editing projects.");
            var next = _projects.Select(Clone).ToList(); var index = next.FindIndex(p => p.Id == project.Id);
            if (index < 0) { if (next.Count >= 20) throw new ArgumentException("Maximum 20 projects."); next.Add(Clone(project)); }
            else { var existing = next[index]; next[index] = project with { Pending = existing.Pending, Reviewed = existing.Reviewed, LastStarted = existing.LastStarted, LastFinished = existing.LastFinished, Status = existing.Status }; }
            Persist(next); _projects = next;
        } finally { _gate.Release(); }
    }
    public async Task DeleteAsync(string id)
    {
        await _gate.WaitAsync(); try { Writable(); if (_running) throw new InvalidOperationException("Wait for discovery to finish before deleting."); var next = _projects.Where(p => p.Id != id).Select(Clone).ToList(); Persist(next); _projects = next; } finally { _gate.Release(); }
    }
    public async Task MarkReviewedAsync(string id, IEnumerable<string> urls)
    {
        await _gate.WaitAsync(); try {
            Writable(); var next = _projects.Select(Clone).ToList(); var p = next.Single(x => x.Id == id); var selected = urls.ToHashSet(StringComparer.Ordinal);
            p.Reviewed = BoundedUrls(p.Reviewed.Concat(p.Pending.Where(selected.Contains)).Distinct(StringComparer.Ordinal).Reverse(), 4000).Reverse().ToArray();
            p.Pending = p.Pending.Where(u => !selected.Contains(u)).ToArray(); Persist(next); _projects = next;
        } finally { _gate.Release(); }
    }
    public async Task CancelActiveAsync()
    {
        await _gate.WaitAsync(); try { _active?.Cancel(); } finally { _gate.Release(); }
    }
    public async Task TickAsync(DateTimeOffset now, CancellationToken token = default)
    {
        GrabberProject? run = null;
        await _gate.WaitAsync(token);
        try {
            if (_running || LoadWarning is not null || _shutdown.IsCancellationRequested) return;
            if (_projects.Any(p => p.Enabled && p.StopAfter <= now)) {
                var expired = _projects.Select(Clone).ToList();
                foreach (var project in expired.Where(p => p.Enabled && p.StopAfter <= now)) { project.Enabled = false; project.Status = "Schedule stop deadline reached"; }
                Persist(expired); _projects = expired;
            }
            var p = _projects.Where(p => p.Enabled && p.NextRun <= now && (p.StopAfter is null || p.StopAfter > now)).OrderBy(p => p.NextRun).FirstOrDefault();
            if (p is null) return;
            var next = _projects.Select(Clone).ToList(); run = next.Single(x => x.Id == p.Id);
            run.LastStarted = now; run.Status = "Running";
            // Claim before network activity. Missed periods coalesce; never replay a backlog after sleep.
            if (run.RepeatMinutes == 0) run.Enabled = false;
            else { run.NextRun = now.AddMinutes(run.RepeatMinutes); if (run.StopAfter is { } deadline && run.NextRun >= deadline) run.Enabled = false; }
            Persist(next); _projects = next; _running = true; run = Clone(run);
        } finally { _gate.Release(); }
        SiteExplorerResult? result = null; string status;
        using var work = CancellationTokenSource.CreateLinkedTokenSource(token, _shutdown.Token);
        await _gate.WaitAsync(); try { _active = work; } finally { _gate.Release(); }
        if (run.StopAfter is { } stop) { var remaining = stop - now; if (remaining > TimeSpan.Zero) work.CancelAfter(remaining > TimeSpan.FromDays(1) ? TimeSpan.FromDays(1) : remaining); }
        try { result = await _discover(new(new Uri(run.StartUrl), run.Extensions, run.MaxPages, run.MaxDepth), work.Token).ConfigureAwait(false); status = $"Discovered {result.Files.Length} links on {result.Pages} pages" + (result.Notes.Length > 0 ? "; warnings: " + new string(string.Join("; ", result.Notes).Take(1000).ToArray()) : ""); }
        catch (OperationCanceledException) { status = "Stopped or interrupted; retained earlier pending results"; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or ArgumentException or System.Text.RegularExpressions.RegexMatchTimeoutException or InvalidOperationException or UnauthorizedAccessException) { status = "Discovery failed; retained earlier pending results. Check URL, robots restrictions and network access."; }
        await _gate.WaitAsync();
        try {
            var next = _projects.Select(Clone).ToList(); var p = next.Single(x => x.Id == run.Id);
            p.LastFinished = DateTimeOffset.UtcNow; p.Status = status;
            if (result is not null) { var reviewed = p.Reviewed.ToHashSet(StringComparer.Ordinal); p.Pending = BoundedUrls(p.Pending.Concat(result.Files.Where(u => !reviewed.Contains(u))).Distinct(StringComparer.Ordinal), 2000); }
            Persist(next); _projects = next;
        } finally { _active = null; _running = false; _gate.Release(); }
    }
    private static string[] BoundedUrls(IEnumerable<string> urls, int count)
    {
        var result = new List<string>(); var characters = 0;
        foreach (var url in urls) { if (url.Length > 8192) continue; if (result.Count >= count || characters + url.Length > 65536) break; result.Add(url); characters += url.Length; }
        return result.ToArray();
    }
    private void Writable() { if (LoadWarning is not null) throw new InvalidOperationException(LoadWarning); }
    private void Persist(List<GrabberProject> projects)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(_path))!; Directory.CreateDirectory(folder);
        var temp = _path + ".tmp";
        try { using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) { JsonSerializer.Serialize(stream, projects, new JsonSerializerOptions { WriteIndented = true }); if (stream.Length > 8 * 1024 * 1024) throw new IOException("Project storage budget exceeded."); stream.Flush(true); } File.Move(temp, _path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private static void Validate(GrabberProject p)
    {
        if (string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 64 || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 100 || !Uri.TryCreate(p.StartUrl, UriKind.Absolute, out var uri) || SiteExplorer.Normalize(uri) is null || p.StartUrl.Length > 4096 || p.Extensions is null || p.Extensions.Length > 512 || p.MaxPages is < 1 or > 50 || p.MaxDepth is < 0 or > 3 || p.RepeatMinutes != 0 && p.RepeatMinutes is < 15 or > 525600 || p.Pending is null || p.Reviewed is null || p.Pending.Length > 2000 || p.Reviewed.Length > 4000 || p.Pending.Concat(p.Reviewed).Any(u => u is null || u.Length > 8192) || p.Pending.Sum(u => (long)(u?.Length ?? 0)) > 65536 || p.Reviewed.Sum(u => (long)(u?.Length ?? 0)) > 65536 || p.Status is null || p.Status.Length > 2000) throw new ArgumentException("Invalid project: use a public HTTP(S) URL, bounded discovery settings and repeat 0 or 15–525600 minutes.");
        var extensions = p.Extensions.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (extensions.Length is < 1 or > 32 || extensions.Any(e => !System.Text.RegularExpressions.Regex.IsMatch(e.TrimStart('.'), "^[a-zA-Z0-9]{1,12}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))) throw new ArgumentException("Use comma-separated file extensions, not wildcards.");
        if (p.StopAfter is { } stop && stop <= p.NextRun && p.Enabled) throw new ArgumentException("Stop-after must follow the next run.");
    }
    public void Dispose() => _shutdown.Cancel();
}
