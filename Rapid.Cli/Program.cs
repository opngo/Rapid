using System.Text.Json;
using System.Text.Json.Serialization;
using Rapid.Core;

namespace Rapid.Cli;

internal static class Program
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static async Task<int> Main(string[] args)
    {
        using var cancel = new CancellationTokenSource(); var presses = 0;
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = Interlocked.Increment(ref presses) == 1; cancel.Cancel(); };
        Console.CancelKeyPress += handler;
        try {
            var options = CliOptions.Parse(args);
            if (options.DataDirectory is { } data) DownloadStore.Directory = data;
            else {
                // Read portable location without applying GUI storage migrations while another owner runs.
                var baseDir = AppContext.BaseDirectory;
                if (File.Exists(Path.Combine(baseDir, "rapid.portable"))) DownloadStore.Directory = Path.Combine(baseDir, "RapidData");
                else if (File.Exists(Path.Combine(baseDir, "..", "rapid.portable"))) DownloadStore.Directory = Path.GetFullPath(Path.Combine(baseDir, "..", "RapidData"));
            }
            if (options.Command == "help") { Console.WriteLine(Help); return 0; }
            if (options.Command == "version") { Console.WriteLine("rapid 1.6.9 / headless .NET 10 / Rapid.Core"); return 0; }
            var ui = new TerminalUi(options);
            if (options.Command == "mascot") { ui.Banner(force: true); return 0; }
            if (options.Command == "list") {
                var sessions = CliSessionSnapshot.ReadAll();
                if (options.Json) Console.WriteLine(JsonSerializer.Serialize(sessions, Json));
                else {
                    Console.WriteLine("CLI sessions (read-only; GUI-owned jobs are not listed)");
                    foreach (var session in sessions) {
                        Console.WriteLine($"{session.Id}  {TerminalUi.Safe(session.Mode)}  {session.Jobs.Count} job(s)");
                        foreach (var job in session.Jobs) Console.WriteLine("  " + job.Status + "  " + TerminalUi.Safe(job.Entry.Name));
                    }
                    if (sessions.Count == 0) Console.WriteLine("No CLI sessions. Try rapid get URL.");
                }
                return 0;
            }
            if (options.Command == "watch") {
                var id = CliSessionSnapshot.ValidateId(options.Values[0]);
                while (true) {
                    cancel.Token.ThrowIfCancellationRequested();
                    var session = CliSessionSnapshot.Load(CliSessionSnapshot.PathFor(id)) ?? throw new IOException("Session not found or invalid.");
                    var live = !session.Finished && CliSessionSnapshot.IsLive(id);
                    var jobs = session.Jobs.Select(j => new JobView(j.Entry.Id, j.Entry.Name,
                        !live && j.Status is DownloadStatus.Queued or DownloadStatus.Downloading ? DownloadStatus.Paused : j.Status,
                        j.Entry.BytesCompleted, j.Entry.TotalBytes, live ? j.BytesPerSecond : 0, j.ProgressOverride, j.Entry.Error)).ToArray();
                    ui.Draw(new(id, session.Mode, jobs, live ? "Observing CLI owner; Ctrl+C detaches only" : "Owner stopped; resume file jobs with rapid resume SESSION"), final: !live);
                    if (!live) return jobs.Any(j => j.Status == DownloadStatus.Failed) ? 1 : 0;
                    await Task.Delay(250, cancel.Token);
                }
            }
            if (options.Command == "get") foreach (var value in options.Values) CliOptions.DownloadUrl(value);
            Uri? seed = options.Command is "mirror" or "discover" ? CliOptions.PublicSeed(options.Values[0]) : null;
            if (options.Command == "discover" && options.DryRun) {
                var result = await SiteExplorer.DiscoverAsync(new(seed!, options.Extensions, options.Pages, options.Depth),
                    options.Json ? null : new Progress<string>(text => Console.Error.WriteLine(TerminalUi.Safe(text))), cancel.Token);
                if (options.Json) Console.WriteLine(JsonSerializer.Serialize(result, Json));
                else { foreach (var url in result.Files) Console.WriteLine(TerminalUi.Safe(url)); foreach (var note in result.Notes) Console.Error.WriteLine(TerminalUi.Safe(note)); }
                return result.Files.Length == 0 ? 1 : 0;
            }
            var idNew = Guid.NewGuid().ToString("N"); var mode = options.Command;
            string output;
            if (options.Command == "resume") {
                idNew = CliSessionSnapshot.ValidateId(options.Values[0]);
                var previous = CliSessionSnapshot.Load(CliSessionSnapshot.PathFor(idNew)) ?? throw new IOException("Session not found or invalid.");
                if (previous.Mode != "get") throw new ArgumentException("resume supports get sessions only. Rerun site commands into a new empty output folder.");
                if (string.IsNullOrWhiteSpace(previous.OutputRoot)) throw new IOException("Session has no output directory.");
                if (options.Output is not null || options.Name is not null) throw new ArgumentException("resume uses the session's original output paths; do not pass --output or --name.");
                output = Path.GetFullPath(previous.OutputRoot); mode = "get";
                var entries = new DownloadStore(Path.Combine(CliSessionSnapshot.Folder, idNew + ".downloads.json")).Load();
                if (entries.Count == 0) throw new IOException("Session resume journal is missing, empty or invalid.");
                foreach (var entry in entries) {
                    CliOptions.DownloadUrl(entry.Url);
                    if (!Path.GetFullPath(entry.TargetDirectory).Equals(output, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                        || entry.FilePath is { } path && !Path.GetFullPath(path).StartsWith(output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                        throw new IOException("Resume journal points outside the session output directory.");
                }
            } else output = options.Output ?? Path.Combine(Environment.CurrentDirectory, "downloads", "rapid-" + idNew[..8]);
            var policy = seed is null ? null : new SiteTransferPolicy(seed, options.MaxBytes);
            using var siteClient = policy?.CreateClient();
            using var host = await EngineHost.CreateAsync(options, idNew, mode, output, siteClient, restore: options.Command == "resume");
            using var monitorStop = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
            var monitor = MonitorAsync(host, ui, monitorStop.Token);
            Exception? failure = null;
            Task? work = null;
            try {
                work = ExecuteAsync(options, host, seed, siteClient, output, cancel.Token);
                if (await Task.WhenAny(work, monitor) == monitor) await monitor;
                await work;
            } catch (Exception ex) { failure = ex; cancel.Cancel(); }
            finally {
                cancel.Cancel();
                monitorStop.Cancel();
                try { await monitor; } catch (OperationCanceledException) { } catch (Exception ex) { failure ??= ex; }
                if (work is not null) { try { await work; } catch (Exception ex) { failure ??= ex; } }
                await host.StopAsync();
            }
            var finalView = await host.ViewAsync();
            if (failure is not null) host.Note = failure is OperationCanceledException ? "Paused. Partial files and session retained." : "Stopped: " + failure.Message;
            ui.Draw(await host.ViewAsync(), final: true);
            Console.WriteLine("Session: " + host.Id);
            Console.WriteLine("Output: " + TerminalUi.Safe(output));
            if (failure is OperationCanceledException) return Volatile.Read(ref presses) > 0 ? 130 : 1;
            if (failure is not null) { Console.Error.WriteLine("rapid: " + TerminalUi.Safe(failure.Message)); return 1; }
            return finalView.Jobs.Any(j => j.Status != DownloadStatus.Complete) ? 1 : 0;
        } catch (OperationCanceledException) { Console.Error.WriteLine("rapid: canceled or timed out"); return cancel.IsCancellationRequested ? 130 : 1; }
        catch (ArgumentException ex) { Console.Error.WriteLine("rapid: " + TerminalUi.Safe(ex.Message)); return 2; }
        catch (Exception ex) { Console.Error.WriteLine("rapid: " + TerminalUi.Safe(ex.Message)); return 1; }
        finally { Console.CancelKeyPress -= handler; }
    }
    private static async Task MonitorAsync(EngineHost host, TerminalUi ui, CancellationToken token)
    {
        long lastSave = 0;
        while (true) {
            token.ThrowIfCancellationRequested();
            if (Environment.TickCount64 - lastSave >= 1000) { await host.PublishAsync(); lastSave = Environment.TickCount64; }
            ui.Draw(await host.ViewAsync());
            await Task.Delay(250, token);
        }
    }
    private static async Task ExecuteAsync(CliOptions options, EngineHost host, Uri? seed, HttpClient? siteClient, string output, CancellationToken token)
    {
        if (options.Command == "get") {
            foreach (var url in options.Values) { token.ThrowIfCancellationRequested(); await host.QueueAsync(url, output, options.Name, options.Connections); }
            host.Note = "HTTP(S) engine / Ctrl+C pauses; second Ctrl+C forces exit";
            await host.WaitAsync(token);
        } else if (options.Command == "resume") {
            host.Note = "Resuming original files; range/validator checks remain enforced";
            await host.WaitAsync(token);
        } else if (options.Command == "mirror") {
            var result = await SiteMirror.MirrorAsync(new(seed!, output, options.Pages, options.Depth, options.Files), siteClient!, host.TransferAsync,
                new Progress<string>(text => host.Note = text), token);
            host.Note = $"Static mirror saved: {result.Pages} pages / {result.Files} files / {result.Skipped} excluded" + (result.Truncated ? " / traversal limits reached" : "");
            host.Note = $"Static mirror: {result.Pages} pages / {result.Files} files / {result.Skipped} excluded" + (result.Truncated ? " / limits reached; partial traversal" : "") + " / open index.html";
        } else if (options.Command == "discover") {
            host.Note = "Discovering public same-origin files (robots and crawl limits apply)";
            var found = await SiteExplorer.DiscoverAsync(new(seed!, options.Extensions, options.Pages, options.Depth), new Progress<string>(text => host.Note = text), token);
            var warnings = found.Notes.Length;
            if (found.Files.Length == 0) throw new IOException("No matching downloadable files were discovered.");
            var count = 0;
            foreach (var url in found.Files.Take(options.Files)) {
                token.ThrowIfCancellationRequested(); await Task.Delay(TimeSpan.FromSeconds(found.CrawlDelaySeconds), token);
                host.Note = $"Downloading discovered file {++count}/{Math.Min(found.Files.Length, options.Files)}";
                var uri = new Uri(url); var name = SiteMirrorName(uri);
                await host.TransferAsync(uri, Path.Combine(output, name), token);
            }
            host.Note = $"Saved {count} discovered files / {warnings} discovery note(s)" + (found.Files.Length > options.Files ? " / --files limit reached" : "") + (warnings > 0 ? " / inspect discover --dry-run for notes" : "");
        }
    }
    // Same deterministic collision-resistant flat names as the mirror, without exposing core internals.
    private static string SiteMirrorName(Uri uri)
    {
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(uri.AbsoluteUri))).ToLowerInvariant()[..24];
        var name = FilePaths.SafeName(Uri.UnescapeDataString(uri.AbsolutePath.Split('/').LastOrDefault() ?? ""), "download");
        return hash + "-" + name;
    }
    private const string Help = """
rapid 1.6.9 - the native download engine, without a GUI

  rapid get URL [URL ...] [-o DIR] [-n 1..32] [-j 1..16] [--name FILE]
  rapid mirror URL [-o EMPTY_DIR] [--pages 20] [--depth 2] [--files 500]
  rapid discover URL [--extensions jpg,png,pdf,zip] [-o DIR]
  rapid discover URL --dry-run [--json]
  rapid resume SESSION
  rapid list [--json]
  rapid watch SESSION
  rapid mascot | version | help

  -o, --output DIR       Destination; default ./downloads/rapid-SESSION_PREFIX
  -n, --connections N    Direct get connections (default 8, maximum 32)
  -j, --jobs N           Direct get parallel files (default 4, maximum 16)
  --name FILE           One get URL; safe output filename, no path
  --limit-kib N         Session cap, KiB/s (0 = unlimited); otherwise app setting
  --pages N             Mirror: 1..100; discover: 1..50 (default 20)
  --depth N             Mirror: 0..4; discover: 0..3 (default 2)
  --files N             Site file cap, 1..2000 (default 500)
  --max-mib N           Site response-byte budget, 1..4096 MiB (default 100)
  --data-dir DIR        Shared data directory; use the same path as the app
  --plain               Append-only progress, no cursor controls or colors
  --no-color            No color; NO_COLOR is also respected
  --json                list, or discover --dry-run only; no banner/progress
  --                    End options (quote URLs containing shell metacharacters)

Ctrl+C pauses owner jobs safely; second Ctrl+C forces exit. watch detaches only.
Site commands: public same-origin HTTP(S), robots, bounded static HTML/CSS.
No browser/JS execution, login bypass, server/database backup, or redirect crawl.
Site transfers use one file/connection; no speed advantage is guaranteed.
CLI-owned rows appear read-only in the app (roughly 2s refresh). No duplicate workers.
Full reference, limitations and examples: clisyntax.md
""";
}
