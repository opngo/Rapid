using System.Net;
using System.Net.Http.Headers;
using Rapid.Core;

namespace Rapid.Tests;

public static partial class Program
{
    private static async Task RunBrowserDownloadTests(Runner runner)
    {
        await runner.Run("concurrent fresh single-stream copies reserve different names before network waits", async () => {
            using var folder = new TempFolder();
            using var http = new HttpClient(new ReliabilityHandler(async (_, ct) => {
                await Task.Delay(100, ct);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3, 4]) };
            }));
            var info = new RemoteFileInfo { FinalUrl = new Uri("https://rapid.invalid/actual.zip?token=CaseSensitive"), TotalLength = 4, SuggestedFileName = "actual.zip", ContentType = "application/zip" };
            var engine = new SegmentedDownloader(http);
            var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => engine.DownloadAsync(new DownloadRequest {
                Url = info.FinalUrl, TargetDirectory = folder.Path, Overwrite = false, ResumeExisting = false,
            }, probedInfo: info)));
            Assert.Equal(6, results.Select(r => r.FilePath).Distinct().Count(), "six independent output paths");
            foreach (var result in results) Assert.True(File.ReadAllBytes(result.FilePath).SequenceEqual(new byte[] { 1, 2, 3, 4 }), "complete original payload");
        });
        await runner.Run("download again completes beside an existing completed file", async () => {
            const long size = 524288;
            await using var server = await TestServer.StartAsync(NextPort(), size);
            using var folder = new TempFolder();
            using var context = new SerialSynchronizationContext();
            DownloadService service = null!;
            var first = await context.InvokeAsync(() => {
                service = new DownloadService(new AppSettings { OverwriteExisting = false, AutoRetry = false }, context);
                return service.Add(server.Url("again.zip").ToString(), new DownloadOptions { Directory = folder.Path });
            });
            await WaitUntil(() => !first.IsRunning && first.Status != DownloadStatus.Queued);
            Assert.Equal(DownloadStatus.Complete, first.Status, first.Error ?? "first transfer");
            var again = await context.InvokeAsync(() => service.Add(first.Url, new DownloadOptions { Directory = folder.Path }));
            await WaitUntil(() => !again.IsRunning && again.Status != DownloadStatus.Queued);
            Assert.Equal(DownloadStatus.Complete, again.Status, again.Error ?? "second transfer");
            Assert.True(first.FilePath != again.FilePath, "download again is an independent file");
            VerifyPattern(first.FilePath!, size); VerifyPattern(again.FilePath!, size);
        });
        await runner.Run("a new duplicate never borrows another paused item's partial file", async () => {
            const long size = 2 * 1024 * 1024;
            await using var server = await TestServer.StartAsync(NextPort(), size, "--throttle", "1500000");
            using var folder = new TempFolder();
            using var context = new SerialSynchronizationContext();
            DownloadService service = null!;
            var first = await context.InvokeAsync(() => {
                service = new DownloadService(new AppSettings { OverwriteExisting = true, AutoRetry = false }, context);
                return service.Add(server.Url("partial.zip").ToString(), new DownloadOptions { Directory = folder.Path, Connections = 2 });
            });
            await WaitUntil(() => first.BytesCompleted > 100000);
            await context.InvokeAsync(() => { service.Pause(first); return true; });
            await WaitUntil(() => !first.IsRunning);
            var partial = first.FilePath!;
            var before = File.ReadAllBytes(partial);
            Assert.True(File.Exists(DownloadState.SidecarPathFor(partial)), "paused download has a resume point");
            var again = await context.InvokeAsync(() => service.Add(first.Url, new DownloadOptions { Directory = folder.Path, Connections = 2 }));
            await WaitUntil(() => !again.IsRunning && again.Status != DownloadStatus.Queued);
            Assert.Equal(DownloadStatus.Complete, again.Status, again.Error ?? "fresh transfer");
            Assert.True(partial != again.FilePath, "new job owns a different output");
            Assert.True(File.ReadAllBytes(partial).SequenceEqual(before), "original partial bytes untouched");
            Assert.True(File.Exists(DownloadState.SidecarPathFor(partial)), "original sidecar retained");
            await context.InvokeAsync(() => { service.Resume(first); return true; });
            await WaitUntil(() => !first.IsRunning && first.Status != DownloadStatus.Queued);
            Assert.Equal(DownloadStatus.Complete, first.Status, first.Error ?? "original resumes");
            Assert.Equal(partial, first.FilePath!, "resume keeps actual owned path");
            VerifyPattern(first.FilePath!, size); VerifyPattern(again.FilePath!, size);
        });
        await runner.Run("edited capture URLs preserve exact signatures but never leak cross-origin sessions", () => {
            var capture = new HandoffRequest { Url = "https://file.test/a?sig=AbC", Cookie = "session=fixture", Referrer = "https://file.test/page", Headers = new() { ["Authorization"] = "Bearer fixture" }, Mime = "application/zip", Size = 123, IsStream = true };
            Assert.True(ReferenceEquals(capture, CaptureContext.ForAddress(capture, capture.Url)), "unchanged capture retains exact context");
            var same = CaptureContext.ForAddress(capture, "https://file.test/a?sig=aBc");
            Assert.Equal("https://file.test/a?sig=aBc", same.Url, "signature case is untouched");
            Assert.Equal(capture.Cookie, same.Cookie, "same-origin auth remains");
            Assert.True(same.Size is null && same.Mime is null && !same.IsStream, "old representation metadata discarded");
            foreach (var other in new[] { "https://other.test/a", "http://file.test/a", "https://file.test:444/a" }) {
                var edited = CaptureContext.ForAddress(capture, other);
                Assert.True(edited.Cookie is null && edited.Headers is null && edited.Referrer is null, "cross-origin edit clears session");
            }
            return Task.CompletedTask;
        });
        await runner.Run("an expired binary link cannot save an HTML or XHTML body as a successful archive", async () => {
            foreach (var type in new[] { "text/html", "application/xhtml+xml" }) {
                using var folder = new TempFolder();
                using var http = new HttpClient(new ReliabilityHandler((_, _) => {
                    var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>sign in</html>") };
                    response.Content.Headers.ContentType = new MediaTypeHeaderValue(type);
                    return Task.FromResult(response);
                }));
                var info = new RemoteFileInfo { FinalUrl = new Uri("https://rapid.invalid/archive.zip"), SuggestedFileName = "archive.zip", ContentType = "application/zip" };
                await ExpectFailure<InvalidOperationException>(() => new SegmentedDownloader(http).DownloadAsync(new DownloadRequest { Url = info.FinalUrl, TargetDirectory = folder.Path, Overwrite = false }, probedInfo: info));
                Assert.True(Directory.GetFiles(folder.Path).All(f => new FileInfo(f).Length == 0), "no error-page bytes saved");
            }
        });
    }
}
