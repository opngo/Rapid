using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Rapid.Core;
using Rapid.Cli;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunCliTests(Runner runner)
    {
        await runner.Run("CLI parser bounds options and rejects unsafe names and unknown flags", () => {
            var options = CliOptions.Parse(["get", "https://example.com/a", "-n", "4", "-j", "2", "--plain"]);
            Assert.Equal(4, options.Connections, "connections"); Assert.Equal(2, options.Jobs, "jobs"); Assert.True(options.Plain, "plain flag");
            foreach (var args in new[] { new[] { "get" }, ["get", "https://example.com/a", "--name", "../evil"], ["get", "https://example.com/a", "-n", "99"], ["mirror", "https://example.com/", "--files", "2"], ["discover", "https://example.com/", "--depth", "4"], ["get", "https://example.com/a", "--wat"], ["get", "https://example.com/a", "--json"], ["get", "https://example.com/a", "--pages", "2"] }) {
                var rejected = false; try { CliOptions.Parse(args); } catch (ArgumentException) { rejected = true; } Assert.True(rejected, string.Join(' ', args));
            }
            Assert.Equal("help", CliOptions.Parse(["mirror", "--help"]).Command, "subcommand help");
            return Task.CompletedTask;
        });
        await runner.Run("ASCII mascot and wordmark are printable; terminal injection is escaped", () => {
            Assert.True(TerminalUi.Ghost.Concat(TerminalUi.Wordmark()).All(line => line.All(c => c is >= ' ' and <= '~')), "ASCII artwork");
            Assert.Equal("bad?[2J?name?", TerminalUi.Safe("bad\u001b[2J\nname\u009b"), "control chars are never interpreted");
            Assert.True(TerminalUi.Ghost.Any(line => line.Contains("||:||")), "two tall logo-inspired eyes");
            Assert.True(TerminalUi.Wordmark().Any(line => line.Contains('.')), "offset shadow"); return Task.CompletedTask;
        });
        await runner.Run("CLI session lock excludes concurrent owners and normalizes crashed jobs", async () => {
            var original = DownloadStore.Directory; var temp = Path.Combine(Path.GetTempPath(), "rapid-cli-test-" + Guid.NewGuid().ToString("N"));
            try {
                DownloadStore.Directory = temp;
                var session = new CliSessionSnapshot { Id = Guid.NewGuid().ToString("N"), Mode = "get" };
                var item = new DownloadItem { Url = "https://example.com/a", Name = "a", TargetDirectory = temp, Status = DownloadStatus.Downloading, BytesPerSecond = 100, BytesCompleted = 50 };
                using (var lease = CliSessionSnapshot.Acquire(session.Id)) {
                    session.Save([item]); Assert.True(CliSessionSnapshot.IsLive(session.Id), "exclusive owner detected");
                    var snapshot = CliSessionSnapshot.ReadAll().Single(); Assert.Equal(DownloadStatus.Downloading, snapshot.Jobs[0].Status, "live status retained");
                    using var oldReader = new FileStream(CliSessionSnapshot.PathFor(session.Id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    item.BytesCompleted = 80; session.Save([item]);
                    Assert.Equal(80L, CliSessionSnapshot.ReadAll().Single().Jobs[0].Entry.BytesCompleted, "atomic replacement allowed while old observer reads");
                }
                var stopped = CliSessionSnapshot.ReadAll().Single(); Assert.Equal(DownloadStatus.Paused, stopped.Jobs[0].Status, "dead owner normalized"); Assert.Equal(0d, stopped.Jobs[0].BytesPerSecond, "no stale speed");
                var invalid = false; try { CliSessionSnapshot.ValidateId("../escape"); } catch (ArgumentException) { invalid = true; } Assert.True(invalid, "path traversal rejected");
                await Task.CompletedTask;
            } finally { DownloadStore.Directory = original; if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        });
        await runner.Run("GUI CLI projections never enter local store queue restart or deletion", async () => {
            var temp = Path.Combine(Path.GetTempPath(), "rapid-cli-projection-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            using var context = new SerialSynchronizationContext();
            try {
                var file = Path.Combine(temp, "protected.bin"); await File.WriteAllTextAsync(file, "keep");
                await context.InvokeAsync(() => {
                    var service = new DownloadService(new AppSettings { AutoRetry = false }, context, new DownloadStore(Path.Combine(temp, "gui.json")));
                    var session = new CliSessionSnapshot { Id = Guid.NewGuid().ToString("N"), Jobs = [new() { Entry = new() { Id = "job", Name = "a", Url = "https://example.com/a", FilePath = file }, Status = DownloadStatus.Queued }] };
                    service.SyncCliSessions([session]); var row = service.Items.Single();
                    Assert.True(row.IsExternal, "external identity"); Assert.False(row.CanPause || row.CanResume, "no local controls");
                    service.Start(row); service.ResumeAll(); service.PauseAll(); service.Remove(row, deleteFiles: true);
                    service.RestartAsync(row).GetAwaiter().GetResult(); service.SetTorrentOrderAsync(row, TorrentOrder.RarestFirst).GetAwaiter().GetResult();
                    service.SetItemSpeedLimit(row, 999); service.RefreshLink(row, "https://other.test/", null, null, null);
                    Assert.Equal(DownloadStatus.Queued, row.Status, "external queue not launched"); Assert.False(row.IsRunning, "no local worker");
                    Assert.Equal("https://example.com/a", row.Url, "refresh cannot mutate external URL");
                    Assert.Equal(0, DownloadStore.ToEntries(service.Items).Count, "external rows excluded from persistence/export");
                    Assert.Equal(1, service.Items.Count, "external remove ignored"); Assert.True(File.Exists(file), "external remove never deletes");
                    session.Jobs[0].Status = DownloadStatus.Complete; session.Jobs[0].Entry.BytesCompleted = 77;
                    service.SyncCliSessions([session]); Assert.Equal(1, service.Items.Count, "no duplicate projection"); Assert.Equal(77L, row.BytesCompleted, "live updates");
                    service.SyncCliSessions([]); Assert.Equal(0, service.Items.Count, "removed journals removed from view");
                });
            } finally { Directory.Delete(temp, true); }
        });
        await runner.Run("site mirror extracts static HTML CSS srcset without executing inline script", () => {
            const string html = "<!-- <a href='no'> --><script src='app.js'>fetch('secret')</script><link href='style.css'><img srcset='a.png 1x, b.png 2x'><a href='next.html'>Next</a><style>x{background:url(bg.png)}</style>";
            var links = SiteMirror.Links(html, false).ToArray();
            foreach (var name in new[] { "app.js", "style.css", "a.png", "b.png", "next.html", "bg.png" }) Assert.True(links.Any(l => l.Value == name), name);
            Assert.False(links.Any(l => l.Value.Contains("secret") || l.Value == "no"), "no script execution/comments");
            var css = SiteMirror.Links("@import 'more.css'; x{background:url('../img/a.png')}", true).Select(l => l.Value).ToArray();
            Assert.True(css.Contains("more.css") && css.Contains("../img/a.png"), "recursive CSS resources"); return Task.CompletedTask;
        });
        await runner.Run("site mirror local names isolate query variants and hostile remote path text", () => {
            var a = SiteMirror.LocalName(new Uri("https://example.com/a?x=1"), true);
            var b = SiteMirror.LocalName(new Uri("https://example.com/a?x=2"), true);
            Assert.False(a == b, "query identity retained"); Assert.True(a.StartsWith("pages/") && a.EndsWith(".html"), "HTML layout");
            var bad = SiteMirror.LocalName(new Uri("https://example.com/%5cCON%3ax"), false);
            Assert.False(bad.Contains('\\') || bad.Contains(':') || bad.Contains(".."), "only safe generated components"); return Task.CompletedTask;
        });
        await runner.Run("offline link rewriting preserves fragments query identity and outside links", () => {
            var seed = new Uri("https://example.com/docs/");
            var paths = new Dictionary<string, string> { ["https://example.com/docs/next.html?x=1"] = "pages/next.html", ["https://example.com/img.png"] = "assets/img.png" };
            var result = SiteMirror.Rewrite("<base href='https://example.com/'><a href='next.html?x=1#section'>n</a><img src='/img.png'><a href='https://other.test/'>out</a>", seed, "pages/root.html", paths, false);
            Assert.True(result.Contains("next.html#section") && result.Contains("../assets/img.png"), "rewritten relative references");
            Assert.True(result.Contains("https://other.test/") && !result.Contains("<base"), "external unchanged and base removed");
            return Task.CompletedTask;
        });
        await runner.Run("public site transport rejects origins redirects compression and oversized range metadata", async () => {
            var origin = new Uri("https://example.com/");
            using var client = new SiteTransferPolicy(origin, 1000, 100).CreateFixtureClient(new ExplorerFixture(request => {
                if (request.RequestUri!.AbsolutePath == "/redirect") return new(HttpStatusCode.Found) { Content = new StringContent(""), Headers = { Location = new Uri("http://127.0.0.1/") } };
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
                if (request.RequestUri.AbsolutePath == "/range") { response.StatusCode = HttpStatusCode.PartialContent; response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 0, 5000); }
                if (request.RequestUri.AbsolutePath == "/gzip") response.Content.Headers.ContentEncoding.Add("gzip");
                return response;
            }));
            foreach (var url in new[] { "https://other.test/", "http://127.0.0.1/", "https://example.com/redirect", "https://example.com/range", "https://example.com/gzip" }) {
                var rejected = false; try { using var response = await client.GetAsync(url); } catch (InvalidOperationException) { rejected = true; } Assert.True(rejected, url);
            }
        });
        await runner.Run("public site transport enforces actual streamed cumulative bytes", async () => {
            var policy = new SiteTransferPolicy(new Uri("https://example.com/"), 5, 100);
            using var client = policy.CreateFixtureClient(new ExplorerFixture(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3, 4]) }));
            await client.GetByteArrayAsync("https://example.com/a");
            var rejected = false; try { await client.GetByteArrayAsync("https://example.com/b"); } catch (Exception ex) when (ex is IOException or HttpRequestException) { rejected = true; }
            Assert.True(rejected, "cumulative body cap"); Assert.True(policy.BytesRead >= 5, "actual bytes counted");
        });
        await runner.Run("mirror integrates the real headless service and publishes offline files with robots scope", async () => {
            var previous = DownloadStore.Directory; var temp = Path.Combine(Path.GetTempPath(), "rapid-mirror-engine-" + Guid.NewGuid().ToString("N"));
            var output = Path.Combine(temp, "site"); var origin = new Uri("https://example.com/docs/");
            try {
                DownloadStore.Directory = Path.Combine(temp, "data");
                var map = new Dictionary<string, (string Body, string Type)> {
                    ["/robots.txt"] = ("User-agent: *\nDisallow: /private\n", "text/plain"),
                    ["/docs/"] = ("<link href='/style.css'><img src='/image.png'><a href='next.html'>next</a><a href='/private/no.html'>no</a><img src='https://other.test/evil.png'>", "text/html"),
                    ["/docs/next.html"] = ("<a href='./'>home</a>", "text/html"),
                    ["/style.css"] = ("x{background:url('/image.png')}", "text/css"),
                    ["/image.png"] = ("opaque-file-bytes", "image/png")
                };
                var requested = new List<string>();
                using var client = new SiteTransferPolicy(origin, 1024 * 1024).CreateFixtureClient(new ExplorerFixture(request => {
                    var path = request.RequestUri!.AbsolutePath; requested.Add(path);
                    if (!map.TryGetValue(path, out var value)) return new(HttpStatusCode.NotFound) { Content = new StringContent("") };
                    var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(value.Body)) };
                    response.Content.Headers.ContentType = new MediaTypeHeaderValue(value.Type); return response;
                }));
                var options = CliOptions.Parse(["mirror", origin.AbsoluteUri, "-o", output, "--pages", "5"]);
                using var host = await EngineHost.CreateAsync(options, Guid.NewGuid().ToString("N"), "mirror", output, client, false);
                try {
                    var result = await SiteMirror.MirrorAsync(new(origin, output, 5, 1, 10), client, host.TransferAsync);
                    Assert.Equal(4, result.Files, "two pages, CSS, image"); Assert.Equal(2, result.Pages, "HTML pages"); Assert.True(File.Exists(result.IndexPath), "offline entry");
                    Assert.False(requested.Any(p => p.StartsWith("/private") || p.Contains("evil")), "scope and robots");
                    var css = File.ReadAllText(Directory.GetFiles(Path.Combine(output, "assets"), "*.css").Single());
                    Assert.False(css.Contains("/image.png"), "CSS rewritten locally");
                    await host.PublishAsync(); var session = CliSessionSnapshot.ReadAll().Single();
                    Assert.Equal(4, session.Jobs.Count, "all native engine jobs visible to GUI"); Assert.True(session.Jobs.All(j => j.Status == DownloadStatus.Complete), "engine completion");
                } finally { await host.StopAsync(); }
            } finally { DownloadStore.Directory = previous; if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        });
        await runner.Run("mirror refuses nonempty output and cancellation; does not overwrite local files", async () => {
            var temp = Path.Combine(Path.GetTempPath(), "rapid-mirror-refusal-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp); await File.WriteAllTextAsync(Path.Combine(temp, "index.html"), "keep");
            using var client = new HttpClient(new ExplorerFixture(_ => Html("")));
            try {
                var rejected = false; try { await SiteMirror.MirrorAsync(new(new Uri("https://example.com/"), temp), client, (_, _, _) => throw new AssertionException("must not transfer")); } catch (IOException) { rejected = true; }
                Assert.True(rejected, "nonempty destination refused"); Assert.Equal("keep", File.ReadAllText(Path.Combine(temp, "index.html")), "existing file unchanged");
                var empty = Path.Combine(temp, "empty"); Directory.CreateDirectory(empty);
                using var cancel = new CancellationTokenSource(); cancel.Cancel(); var canceled = false;
                try { await SiteMirror.MirrorAsync(new(new Uri("https://example.com/"), empty), client, (_, _, _) => throw new AssertionException("must not transfer"), token: cancel.Token); } catch (OperationCanceledException) { canceled = true; }
                Assert.True(canceled, "cancellation propagates before first transfer");
            } finally { Directory.Delete(temp, true); }
        });
    }
}
