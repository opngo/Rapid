using System.Net;
using System.Net.Http.Headers;
using Rapid.Core;

namespace Rapid.Tests;

public static partial class Program
{
    private sealed class ReliabilityHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request, token);
    }
    private static DownloadRequest ProbeRequest() => new() { Url = new Uri("https://rapid.invalid/file.bin"), TargetDirectory = Path.GetTempPath() };
    private static HttpResponseMessage ProbeOk() {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent([42]) };
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 0, 4096);
        return response;
    }
    private static async Task ExpectFailure<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new AssertionException("expected " + typeof(T).Name);
    }
    private static async Task RunReliabilityTests(Runner runner)
    {
        await runner.Run("background suspension blocks new queue starts until the window is restored", async () => {
            await using var server = await TestServer.StartAsync(NextPort(), 1024 * 1024);
            using var folder = new TempFolder();
            using var context = new SerialSynchronizationContext();
            var original = DownloadStore.Directory;
            DownloadStore.Directory = Path.Combine(folder.Path, "data");
            try {
                DownloadService? service = null;
                DownloadItem? item = null;
                var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                await context.InvokeAsync(() => {
                    service = new DownloadService(new AppSettings { DownloadFolder = folder.Path, SortByType = false }, context);
                    service.Completed += _ => finished.TrySetResult();
                    service.Failed += failed => finished.TrySetException(new Exception(failed.Error));
                    service.SetStartsSuspended(true);
                    item = service.Add(server.Url("background.bin").ToString());
                    return true;
                });
                await Task.Delay(200);
                await context.InvokeAsync(() => {
                    Assert.True(service!.StartsSuspended, "suspended policy");
                    Assert.Equal(DownloadStatus.Queued, item!.Status, "new work stays queued");
                    Assert.False(item.IsRunning, "no hidden transfer starts");
                    service.SetStartsSuspended(false);
                    return true;
                });
                await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.Equal(DownloadStatus.Complete, item!.Status, "queued transfer starts after restoration");
            } finally { DownloadStore.Directory = original; }
        });
        await runner.Run("probe retries transient failures", async () => {
            var attempts = 0;
            using var client = new HttpClient(new ReliabilityHandler((_, _) => Task.FromResult(++attempts < 3 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : ProbeOk())));
            var info = await HttpProbe.ProbeAsync(client, ProbeRequest(), CancellationToken.None);
            Assert.Equal(3, attempts, "attempt count"); Assert.Equal(4096L, info.TotalLength!.Value, "metadata size");
        });
        await runner.Run("probe does not retry permanent 404", async () => {
            var attempts = 0;
            using var client = new HttpClient(new ReliabilityHandler((_, _) => { attempts++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)); }));
            await ExpectFailure<HttpRequestException>(() => HttpProbe.ProbeAsync(client, ProbeRequest(), CancellationToken.None));
            Assert.Equal(1, attempts, "attempt count");
        });
        await runner.Run("probe caller cancellation is not retried", async () => {
            var attempts = 0;
            using var client = new HttpClient(new ReliabilityHandler(async (_, token) => { attempts++; await Task.Delay(Timeout.InfiniteTimeSpan, token); return ProbeOk(); }));
            using var cancellation = new CancellationTokenSource(50);
            await ExpectFailure<OperationCanceledException>(() => HttpProbe.ProbeAsync(client, ProbeRequest(), cancellation.Token));
            Assert.Equal(1, attempts, "attempt count");
        });
        await runner.Run("stalled probe headers have a bounded retry count", async () => {
            var original = HttpProbe.HeaderTimeout;
            try {
                HttpProbe.HeaderTimeout = TimeSpan.FromMilliseconds(30);
                var attempts = 0;
                using var client = new HttpClient(new ReliabilityHandler(async (_, token) => { attempts++; await Task.Delay(Timeout.InfiniteTimeSpan, token); return ProbeOk(); }));
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                await ExpectFailure<IOException>(() => HttpProbe.ProbeAsync(client, ProbeRequest(), deadline.Token));
                Assert.Equal(3, attempts, "bounded attempts");
            } finally { HttpProbe.HeaderTimeout = original; }
        });
        await runner.Run("probe rejects invalid Content-Range", async () => {
            using var client = new HttpClient(new ReliabilityHandler((_, _) => {
                var response = ProbeOk(); response.Content.Headers.ContentRange = new ContentRangeHeaderValue(5, 5, 4096); return Task.FromResult(response);
            }));
            await ExpectFailure<InvalidOperationException>(() => HttpProbe.ProbeAsync(client, ProbeRequest(), CancellationToken.None));
        });
        await runner.Run("requests use identity encoding and HTTP2 with fallback", () => {
            using var message = HttpProbe.BuildRequest(new DownloadRequest { Url = new Uri("https://rapid.invalid/a"), TargetDirectory = ".", Headers = new Dictionary<string,string> { ["Accept-Encoding"] = "gzip" } });
            Assert.Equal("identity", string.Join(",", message.Headers.AcceptEncoding.Select(x => x.Value)), "encoding");
            Assert.Equal(HttpVersion.Version20, message.Version, "preferred version");
            Assert.Equal(HttpVersionPolicy.RequestVersionOrLower, message.VersionPolicy, "fallback policy");
            return Task.CompletedTask;
        });
        await runner.Run("single stream cannot silently complete with the wrong length", async () => {
            using var folder = new TempFolder();
            using var client = new HttpClient(new ReliabilityHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) })));
            var request = new DownloadRequest { Url = new Uri("https://rapid.invalid/a"), TargetDirectory = folder.Path };
            var info = new RemoteFileInfo { FinalUrl = request.Url, TotalLength = 5, SuggestedFileName = "length.bin", SupportsRanges = false };
            await ExpectFailure<IOException>(() => new SegmentedDownloader(client).DownloadAsync(request, probedInfo: info));
        });
        await runner.Run("disk full and permission failures are not network retries", () => {
            Assert.True(RetryPolicy.IsPermanent(new IOException("disk full", unchecked((int)0x80070070))), "disk full permanent");
            Assert.True(RetryPolicy.IsPermanent(new UnauthorizedAccessException()), "permission failure permanent");
            Assert.False(RetryPolicy.IsPermanent(new IOException("connection dropped")), "network IO retryable");
            return Task.CompletedTask;
        });
    }
}
