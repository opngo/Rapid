using System.Net;
using System.Net.Http.Headers;

namespace Rapid.Core;

/// <summary>
/// Asks the server what we are dealing with before committing to a strategy.
/// Uses a one-byte ranged GET rather than HEAD: plenty of servers and CDNs either
/// reject HEAD or answer it with headers that disagree with the real GET.
/// </summary>
public static class HttpProbe
{
    internal static TimeSpan HeaderTimeout { get; set; } = TimeSpan.FromSeconds(30);

    public static async Task<RemoteFileInfo> ProbeAsync(
        HttpClient http, DownloadRequest request, CancellationToken ct)
    {
        // Recreate the request on each attempt. Never retry authentication failures or caller cancellation.
        for (var attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try {
                // Waiting for a host slot is not a network stall; acquire it before starting the timer.
                using var lease = request.HostBudget is { } budget
                    ? await budget.AcquireAsync(request.Url, ct).ConfigureAwait(false) : null;
                deadline.CancelAfter(HeaderTimeout);
                return await ProbeOnceAsync(http, request, deadline.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && deadline.IsCancellationRequested)
            {
                if (attempt >= 3) throw new IOException("The server did not send download metadata before the header timeout.");
            }
            catch (HttpRequestException ex) when (!RetryPolicy.IsPermanent(ex) && attempt < 3)
            {
                await RetryPolicy.WaitAsync(RetryPolicy.DelayFor(ex, RetryPolicy.Backoff(attempt)), ct).ConfigureAwait(false);
                continue;
            }
            await RetryPolicy.WaitAsync(RetryPolicy.Backoff(attempt), ct).ConfigureAwait(false);
        }
    }

    private static async Task<RemoteFileInfo> ProbeOnceAsync(
        HttpClient http, DownloadRequest request, CancellationToken ct)
    {
        using var probe = BuildRequest(request);
        probe.Headers.Range = new RangeHeaderValue(0, 0);

        using var response = await http
            .SendAsync(probe, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);

        request.HostBudget?.Observe(response, request.Url);
        RetryPolicy.EnsureSuccess(response);

        var finalUrl = response.RequestMessage?.RequestUri ?? request.Url;
        var supportsRanges = response.StatusCode == HttpStatusCode.PartialContent;
        if (supportsRanges && response.Content.Headers.ContentRange is not { Unit: "bytes", From: 0, To: 0, Length: > 0 })
            throw new InvalidOperationException("The server returned an invalid Content-Range for the metadata probe.");

        // A 206 reports the true size in Content-Range; a 200 means the server ignored
        // the Range header entirely and is about to stream the whole body at us.
        long? total = supportsRanges
            ? response.Content.Headers.ContentRange?.Length
            : response.Content.Headers.ContentLength;

        return new RemoteFileInfo
        {
            FinalUrl = finalUrl,
            TotalLength = total,
            SupportsRanges = supportsRanges && total is > 0,
            SuggestedFileName = request.FileName is { } chosen
                ? FilePaths.SafeName(chosen, "download.bin")
                : ResolveFileName(response, finalUrl),
            ContentType = response.Content.Headers.ContentType?.MediaType,
            // Weak tags permit semantically equivalent but byte-different representations.
            // That is fine for a web cache. It is not permission to stitch their ranges.
            Validator = response.Headers.ETag is { IsWeak: false } tag ? tag.ToString()
                        : response.Content.Headers.LastModified?.ToString("R"),
            LastModified = response.Content.Headers.LastModified,
        };
    }

    /// <summary>A GET carrying the browser context, sent to <paramref name="target"/> when the
    /// probe found the file elsewhere. The session only goes along on the same origin.</summary>
    public static HttpRequestMessage BuildRequest(DownloadRequest request, Uri? target = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Get, target ?? request.Url) {
            Version = HttpVersion.Version20, VersionPolicy = HttpVersionPolicy.RequestVersionOrLower };

        foreach (var (name, value) in request.Headers)
            message.Headers.TryAddWithoutValidation(name, value);

        // Byte offsets must refer to the uncompressed representation on every request.
        message.Headers.Remove("Accept-Encoding");
        message.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");

        if (!string.IsNullOrEmpty(request.Cookie))
            message.Headers.TryAddWithoutValidation("Cookie", request.Cookie);

        if (target is not null && !SafeRedirects.SameOrigin(request.Url, target))
            SafeRedirects.StripSession(message.Headers);

        return message;
    }

    internal static bool IsWebPage(string? type) =>
        string.Equals(type, "text/html", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);

    internal static void EnsureSameRepresentation(HttpResponseMessage response, RemoteFileInfo info)
    {
        // A signed link can expire between metadata and body requests. Do not write a
        // successful-HTTP login/error page into a ZIP, installer or video.
        if (IsWebPage(response.Content.Headers.ContentType?.MediaType) && !IsWebPage(info.ContentType))
            throw new InvalidOperationException("The download link returned a web page instead of the file after the metadata check. Refresh the link from the original site, or keep this download in the browser.");
    }

    private static string ResolveFileName(HttpResponseMessage response, Uri finalUrl)
    {
        var disposition = response.Content.Headers.ContentDisposition;
        var fromHeader = disposition?.FileNameStar ?? disposition?.FileName;
        if (!string.IsNullOrWhiteSpace(fromHeader))
            return FilePaths.SafeName(fromHeader.Trim('"'), "download.bin");

        var fromPath = Path.GetFileName(Uri.UnescapeDataString(finalUrl.AbsolutePath));
        return FilePaths.SafeName(fromPath, "download.bin");
    }
}
