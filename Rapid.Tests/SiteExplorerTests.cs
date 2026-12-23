using Rapid.Core;
using System.Net;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunSiteExplorerTests(Runner runner)
    {
        await runner.Run("crawler rejects local special and transition addresses", () => {
            foreach (var address in new[] { "127.0.0.1", "10.1.2.3", "172.16.2.3", "192.168.0.1", "169.254.169.254", "100.64.0.1", "0.0.0.0", "224.0.0.1", "::1", "fc00::1", "fe80::1", "::ffff:127.0.0.1", "2001:db8::1", "2002:7f00:1::1" }) Assert.False(SiteExplorer.IsPublicAddress(IPAddress.Parse(address)), address);
            Assert.True(SiteExplorer.IsPublicAddress(IPAddress.Parse("8.8.8.8")), "ordinary public IPv4");
            Assert.True(SiteExplorer.IsPublicAddress(IPAddress.Parse("2606:4700:4700::1111")), "ordinary global IPv6");
            return Task.CompletedTask;
        });
        await runner.Run("crawler normalization rejects credentials protocols and encoded separators", () => {
            foreach (var address in new[] { "file:///etc/passwd", "https://user:pass@example.com/", "http://127.0.0.1/", "https://example.com:8443/", "https://example.com/files/%2fprivate" }) Assert.True(SiteExplorer.Normalize(new Uri(address)) is null, address);
            Assert.Equal("https://example.com/files/a.pdf", SiteExplorer.Normalize(new Uri("https://example.com/files/a.pdf#fragment"))!.AbsoluteUri, "fragment dedup");
            return Task.CompletedTask;
        });
        await runner.Run("crawler extracts static links without comments scripts or base redirection", () => {
            var links = SiteExplorer.ExtractLinks("<base href='https://other.test/'><!-- <a href='bad.pdf'> --><script>\"<a href='evil.pdf'>\"</script><a href='a.pdf?x=1&amp;y=2'>A</a><img src=photo.jpg><a href='javascript:alert(1)'>x</a>", new Uri("https://example.com/files/")).Select(u => u.AbsoluteUri).ToArray();
            Assert.Equal(2, links.Length, "only static real attributes");
            Assert.True(links.Contains("https://example.com/files/a.pdf?x=1&y=2") && links.Contains("https://example.com/files/photo.jpg"), "relative URLs and HTML entities");
            return Task.CompletedTask;
        });
        await runner.Run("crawler robots groups path precedence and wildcards", () => {
            const string robots = "User-agent: *\nDisallow: /private\nAllow: /private/public\nDisallow: /*.zip$\nUser-agent: other\nDisallow: /\n";
            Assert.False(SiteExplorer.RobotsAllowed(robots, "/private/a"), "disallowed subtree");
            Assert.True(SiteExplorer.RobotsAllowed(robots, "/private/public/a"), "longer allow");
            Assert.False(SiteExplorer.RobotsAllowed(robots, "/files/a.zip"), "wildcard extension");
            Assert.True(SiteExplorer.RobotsAllowed(robots, "/files/a.pdf"), "other agent ignored");
            return Task.CompletedTask;
        });
        await runner.Run("crawler discovery respects scope depth extension and dedup budgets", async () => {
            var requests = new List<string>();
            using var client = new HttpClient(new ExplorerFixture(request => {
                requests.Add(request.RequestUri!.AbsolutePath);
                return Html(request.RequestUri.AbsolutePath switch {
                    "/robots.txt" => "User-agent: *\nDisallow: /files/secret.pdf",
                    "/files/" => "<a href='a.pdf'>a</a><a href='a.pdf#x'>dup</a><a href='secret.pdf'>no</a><a href='/outside.pdf'>outside</a><a href='https://other.test/files/b.pdf'>cross origin</a><a href='next.html'>next</a>",
                    _ => "<img src='b.jpg'><a href='deep.html'>deeper</a>"
                });
            }));
            var result = await SiteExplorer.DiscoverAsync(new(new Uri("https://example.com/files/"), "pdf,jpg", 5, 1), client, null, default);
            Assert.Equal(2, result.Files.Length, "only selected scoped nonrestricted files");
            Assert.Equal(2, result.Pages, "depth bounded");
            Assert.True(requests.SequenceEqual(new[] { "/robots.txt", "/files/", "/files/next.html" }), "no discovered file downloads or off-scope fetches");
        });
        await runner.Run("crawler fails closed on robots errors and never follows redirects", async () => {
            var requests = 0;
            using var client = new HttpClient(new ExplorerFixture(_ => { requests++; return new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("http://127.0.0.1/private") } }; }));
            var result = await SiteExplorer.DiscoverAsync(new(new Uri("https://example.com/")), client, null, default);
            Assert.Equal(1, requests, "only robots attempted"); Assert.Equal(0, result.Pages, "redirect not followed");
        });
        await runner.Run("crawler honors cancellation and stops on access denial", async () => {
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel(); var threw = false;
            using var client = new HttpClient(new ExplorerFixture(request => request.RequestUri!.AbsolutePath == "/robots.txt" ? Html("") : new HttpResponseMessage(HttpStatusCode.Forbidden)));
            try { await SiteExplorer.DiscoverAsync(new(new Uri("https://example.com/")), client, null, cancelled.Token); } catch (OperationCanceledException) { threw = true; }
            Assert.True(threw, "cancellation propagates");
            var result = await SiteExplorer.DiscoverAsync(new(new Uri("https://example.com/")), client, null, default);
            Assert.True(result.Notes.Any(n => n.Contains("access")), "denial explained"); Assert.Equal(0, result.Pages, "denied content not parsed");
        });
        await runner.Run("crawler rejects oversized HTML before parsing", async () => {
            using var client = new HttpClient(new ExplorerFixture(request => request.RequestUri!.AbsolutePath == "/robots.txt" ? Html("") : Html(new string('x', 1024 * 1024 + 1))));
            var result = await SiteExplorer.DiscoverAsync(new(new Uri("https://example.com/")), client, null, default);
            Assert.Equal(0, result.Pages, "oversized page skipped"); Assert.Equal(0, result.Files.Length, "no results");
        });
    }
    private static HttpResponseMessage Html(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, System.Text.Encoding.UTF8, "text/html") };
    private sealed class ExplorerFixture(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(response(request)); }
    }
}
