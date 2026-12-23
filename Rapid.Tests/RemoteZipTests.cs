using Rapid.Core;
using System.Net;
using System.Net.Http.Headers;
using System.IO.Compression;
namespace Rapid.Tests;
public static partial class Program
{
    private static readonly Uri ZipUrl = new("https://example.com/archive.zip");
    private static byte[] RemoteZipBytes(bool deflate = false)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true)) {
            var big = zip.CreateEntry("unselected.bin", CompressionLevel.NoCompression);
            using (var stream = big.Open()) { var bytes = new byte[2 * 1024 * 1024]; new Random(42).NextBytes(bytes); stream.Write(bytes); }
            var small = zip.CreateEntry("folder/selected.txt", deflate ? CompressionLevel.Optimal : CompressionLevel.NoCompression);
            using var writer = new StreamWriter(small.Open()); writer.Write("chosen payload");
        }
        return memory.ToArray();
    }
    private static HttpResponseMessage ZipRange(HttpRequestMessage request, byte[] bytes, string tag = "\"stable\"")
    {
        var range = request.Headers.Range!.Ranges.Single(); var start = range.From!.Value; var end = range.To!.Value;
        var result = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(bytes[(int)start..((int)end + 1)]) };
        result.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, bytes.Length);
        result.Headers.ETag = EntityTagHeaderValue.Parse(tag); return result;
    }
    private static async Task RunRemoteZipTests(Runner runner)
    {
        await runner.Run("remote ZIP selectively retrieves stored and deflated entries without downloading full archive", async () => {
            foreach (var deflate in new[] { false, true }) {
                var bytes = RemoteZipBytes(deflate); long transferred = 0; var conditional = 0;
                using var client = new HttpClient(new ExplorerFixture(request => {
                    Assert.Equal("identity", request.Headers.AcceptEncoding.Single().Value, "identity encoding");
                    if (request.Headers.IfMatch.Count > 0) conditional++;
                    var response = ZipRange(request, bytes); transferred += response.Content.Headers.ContentLength!.Value; return response;
                }));
                var listing = await RemoteZipExplorer.InspectAsync(ZipUrl, client, default);
                Assert.Equal(2, listing.Members.Count, "file count");
                using var folder = new TempFolder();
                var output = await RemoteZipExplorer.ExtractAsync(listing, [listing.Members[1]], folder.Path, client, null, default);
                Assert.Equal("chosen payload", File.ReadAllText(Path.Combine(output, "folder/selected.txt")), "selected bytes");
                Assert.False(File.Exists(Path.Combine(output, "unselected.bin")), "not selected");
                Assert.True(transferred < bytes.Length / 2, "not full download, including directory overhead");
                Assert.True(conditional > 0, "identity pinned with If-Match");
            }
        });
        await runner.Run("remote ZIP rejects full responses redirects weak validators malformed ranges and encoded content", async () => {
            var bytes = RemoteZipBytes();
            for (var mode = 0; mode < 10; mode++) {
                var scenario = mode;
                using var client = new HttpClient(new ExplorerFixture(request => {
                    var response = ZipRange(request, bytes);
                    switch (scenario) {
                        case 0: response.StatusCode = HttpStatusCode.OK; break;
                        case 1: response.StatusCode = HttpStatusCode.Found; response.Headers.Location = new Uri("http://127.0.0.1/"); break;
                        case 2: response.Headers.ETag = EntityTagHeaderValue.Parse("W/\"weak\""); break;
                        case 3: response.Headers.ETag = null; break;
                        case 4: response.Content.Headers.ContentRange = new ContentRangeHeaderValue(1, 1, bytes.Length); break;
                        case 5: response.Content.Headers.ContentEncoding.Add("gzip"); break;
                        case 6: response.Content.Headers.ContentLength = 2; break;
                        case 7: response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 0, ZipExplorer.MaxArchiveBytes + 1); break;
                        case 8:
                        case 9:
                            response.Content = new ByteArrayContent(scenario == 8 ? [] : new byte[] { 0, 1 });
                            response.Content.Headers.ContentLength = 1;
                            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 0, bytes.Length); break;
                    }
                    return response;
                }));
                var failed = false; try { await RemoteZipExplorer.InspectAsync(ZipUrl, client, default); } catch (Exception ex) when (ex is InvalidDataException or IOException) { failed = true; }
                Assert.True(failed, "reject scenario " + scenario);
            }
        });
        await runner.Run("remote ZIP refuses source mutation and publishes no selected output", async () => {
            var bytes = RemoteZipBytes(); var changed = false;
            using var client = new HttpClient(new ExplorerFixture(request => ZipRange(request, bytes, changed ? "\"changed\"" : "\"stable\"")));
            var listing = await RemoteZipExplorer.InspectAsync(ZipUrl, client, default); changed = true;
            using var folder = new TempFolder(); var failed = false;
            try { await RemoteZipExplorer.ExtractAsync(listing, [listing.Members[1]], folder.Path, client, null, default); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "changed tag rejected"); Assert.Equal(0, Directory.GetDirectories(folder.Path).Length, "nothing published");
        });
        await runner.Run("remote ZIP rejects corrupt payload and removes staging", async () => {
            var bytes = RemoteZipBytes();
            using var client = new HttpClient(new ExplorerFixture(request => ZipRange(request, bytes)));
            var listing = await RemoteZipExplorer.InspectAsync(ZipUrl, client, default);
            var at = bytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes("chosen payload")); bytes[at] ^= 1;
            using var folder = new TempFolder(); var failed = false;
            try { await RemoteZipExplorer.ExtractAsync(listing, [listing.Members[1]], folder.Path, client, null, default); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "CRC enforced even with lying unchanged ETag"); Assert.Equal(0, Directory.GetDirectories(folder.Path).Length, "staging cleaned");
        });
        await runner.Run("remote ZIP bounds network reads and observes cancellation after inspection", async () => {
            var bytes = RemoteZipBytes(); var requests = 0;
            using var client = new HttpClient(new ExplorerFixture(request => { requests++; return ZipRange(request, bytes); }));
            using var stream = new RemoteZipExplorer.RangeStream(client, ZipUrl, null, 0, 70000, default);
            stream.Position = 1000; var buffer = new byte[65536]; stream.ReadExactly(buffer);
            stream.Position = 100000; var failed = false;
            try { stream.ReadByte(); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "byte budget enforced before request"); Assert.Equal(2, requests, "no over-budget fetch");
            using var cancel = new CancellationTokenSource();
            using var cancelled = new RemoteZipExplorer.RangeStream(client, ZipUrl, null, 0, 70000, cancel.Token); cancel.Cancel(); failed = false;
            try { cancelled.ReadByte(); } catch (OperationCanceledException) { failed = true; }
            Assert.True(failed, "in-progress session cancellation");
        });
        await runner.Run("remote ZIP unsafe URLs and cancellation send no requests", async () => {
            var requests = 0;
            using var client = new HttpClient(new ExplorerFixture(_ => { requests++; throw new Exception("must not fetch"); }));
            foreach (var url in new[] { "http://example.com/a.zip", "https://127.0.0.1/a.zip", "https://user:pass@example.com/a.zip", "https://example.com:8443/a.zip", "https://example.com/a.zip#fragment" }) {
                var failed = false; try { await RemoteZipExplorer.InspectAsync(new Uri(url), client, default); } catch (ArgumentException) { failed = true; }
                Assert.True(failed, "unsafe URL refused");
            }
            using var cancel = new CancellationTokenSource(); cancel.Cancel(); var cancelled = false;
            try { await RemoteZipExplorer.InspectAsync(ZipUrl, client, cancel.Token); } catch (OperationCanceledException) { cancelled = true; }
            Assert.True(cancelled, "cancelled"); Assert.Equal(0, requests, "no requests");
        });
    }
}
