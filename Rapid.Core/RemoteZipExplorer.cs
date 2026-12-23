using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;

namespace Rapid.Core;

public sealed record RemoteZipListing(Uri Url, string ETag, long ArchiveBytes, IReadOnlyList<ZipMember> Members);

/// <summary>Opt-in public HTTPS range reader. Never falls back to a whole-archive download.</summary>
public static class RemoteZipExplorer
{
    public const long MaxNetworkBytes = 256L * 1024 * 1024;
    private static HttpClient Client()
    {
        var client = SiteExplorer.CreateClient(); // Validated public DNS, pinned connect, no redirects/proxy/cookies.
        client.DefaultRequestHeaders.UserAgent.Clear();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("RapidRemoteZip/1.6.9");
        return client;
    }
    public static async Task<RemoteZipListing> InspectAsync(Uri url, CancellationToken token = default)
    {
        using var client = Client(); return await InspectAsync(url, client, token);
    }
    internal static Task<RemoteZipListing> InspectAsync(Uri url, HttpClient client, CancellationToken token) => Task.Run(() => {
        Validate(url);
        using var stream = new RangeStream(client, url, null, 0, 16 * 1024 * 1024, token);
        ZipExplorer.Preflight(stream); stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entries = ZipExplorer.Inspect(zip, token);
        return new RemoteZipListing(url, stream.Tag, stream.Length, Array.AsReadOnly(entries));
    }, token);
    public static async Task<string> ExtractAsync(RemoteZipListing listing, IReadOnlyList<ZipMember> selection, string destination, IProgress<string>? progress = null, CancellationToken token = default)
    {
        using var client = Client(); return await ExtractAsync(listing, selection, destination, client, progress, token);
    }
    internal static Task<string> ExtractAsync(RemoteZipListing listing, IReadOnlyList<ZipMember> selection, string destination, HttpClient client, IProgress<string>? progress, CancellationToken token)
    {
        Validate(listing.Url);
        if (selection.Any(member => !listing.Members.Contains(member))) throw new ArgumentException("Select entries from the inspected archive.");
        return ZipExplorer.ExtractFromStreamAsync(() => new RangeStream(client, listing.Url, listing.ETag, listing.ArchiveBytes, MaxNetworkBytes, token), selection, destination, progress, token);
    }
    private static void Validate(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme != "https" || SiteExplorer.Normalize(url) is null || url.Fragment.Length != 0)
            throw new ArgumentException("Use a direct public HTTPS ZIP URL on the standard port, without credentials or a fragment.");
    }
    internal sealed class RangeStream : Stream
    {
        private readonly HttpClient client;
        private readonly Uri url;
        private readonly CancellationToken token;
        private readonly long budget;
        private long length, position, fetched;
        private int requests;
        private byte[] cache = [];
        private long cacheStart = -1;
        public string Tag { get; private set; }
        public RangeStream(HttpClient client, Uri url, string? tag, long length, long budget, CancellationToken token)
        {
            this.client = client; this.url = url; this.token = token; this.budget = budget; this.length = length; Tag = tag ?? "";
            if (tag is not null && (!EntityTagHeaderValue.TryParse(tag, out var parsed) || parsed.IsWeak || parsed.Tag == "*")) throw new InvalidDataException("A strong archive ETag is required.");
            cache = Fetch(0, 0); cacheStart = 0;
        }
        private byte[] Fetch(long start, long end) => FetchAsync(start, end).GetAwaiter().GetResult();
        private async Task<byte[]> FetchAsync(long start, long end)
        {
            token.ThrowIfCancellationRequested();
            if (++requests > 8192 || fetched + end - start + 1 > budget) throw new InvalidDataException("Remote ZIP request/byte budget exceeded. Download the archive normally instead.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(30)); var ct = timeout.Token;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(start, end); request.Headers.AcceptEncoding.ParseAdd("identity");
            if (Tag.Length > 0) request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(Tag));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            var range = response.Content.Headers.ContentRange;
            var etag = response.Headers.ETag;
            if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentEncoding.Count != 0 || range?.Unit != "bytes" || range.From != start || range.To != end || !range.HasLength || range.Length is <= 0 or > ZipExplorer.MaxArchiveBytes || response.Content.Headers.ContentLength != end - start + 1)
                throw new InvalidDataException("Server must return exact, unencoded byte ranges. Redirects and full-download fallback are refused.");
            if (etag is null || etag.IsWeak || etag.Tag == "*" || Tag.Length > 0 && etag.ToString() != Tag || length > 0 && range.Length != length)
                throw new InvalidDataException("Archive changed or server has no stable strong ETag. Inspect it again or download normally.");
            Tag = etag.ToString(); length = range.Length!.Value;
            var bytes = new byte[checked((int)(end - start + 1))];
            using var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await body.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
            var extra = new byte[1]; if (await body.ReadAsync(extra, ct).ConfigureAwait(false) != 0) throw new InvalidDataException("Range body exceeded its declared size.");
            fetched += bytes.Length; return bytes;
        }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            token.ThrowIfCancellationRequested(); if (position >= length || buffer.Length == 0) return 0;
            if (position < cacheStart || position >= cacheStart + cache.Length) {
                cacheStart = position; cache = Fetch(position, Math.Min(length - 1, position + 65535));
            }
            var count = (int)Math.Min(buffer.Length, cacheStart + cache.Length - position);
            cache.AsSpan((int)(position - cacheStart), count).CopyTo(buffer); position += count; return count;
        }
        public override long Seek(long offset, SeekOrigin origin)
        {
            var next = checked((origin switch { SeekOrigin.Begin => 0, SeekOrigin.Current => position, SeekOrigin.End => length, _ => throw new ArgumentException("Invalid seek.") }) + offset);
            if (next < 0 || next > length) throw new IOException("Remote ZIP seek outside archive."); return position = next;
        }
        public override long Position { get => position; set => Seek(value, SeekOrigin.Begin); }
        public override long Length => length;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
