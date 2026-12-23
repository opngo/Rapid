using System.Net;

namespace Rapid.Core;

/// <summary>Public same-origin crawler transport, also passed to the ordinary transfer engine.
/// Caps actual response bytes (including retries/probes), not just advertised lengths.</summary>
public sealed class SiteTransferPolicy
{
    private long _remaining;
    private readonly long _resourceLimit;
    private readonly long _maxBytes;
    private readonly Uri _origin;
    public SiteTransferPolicy(Uri origin, long maxBytes, long maxResourceBytes = 32 * 1024 * 1024) {
        if (maxBytes <= 0 || maxResourceBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        _origin = origin; _remaining = _maxBytes = maxBytes; _resourceLimit = maxResourceBytes;
    }
    private int _requests;
    public long BytesRead => _maxBytes - Interlocked.Read(ref _remaining);
    public HttpClient CreateClient() => SiteExplorer.CreateClient(inner => new Guard(this, inner));
    internal HttpClient CreateFixtureClient(HttpMessageHandler inner) => new(new Guard(this, inner));
    private sealed class Guard(SiteTransferPolicy policy, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var uri = request.RequestUri;
            if (uri is null || SiteExplorer.Normalize(uri) is null || uri.GetLeftPart(UriPartial.Authority) != policy._origin.GetLeftPart(UriPartial.Authority))
                throw new InvalidOperationException("Site transfers must stay on the public seed origin; redirects are not followed.");
            if (Interlocked.Increment(ref policy._requests) > 10000 || Interlocked.Read(ref policy._remaining) <= 0)
                throw new InvalidOperationException("Site request/byte budget exhausted.");
            var response = await base.SendAsync(request, token);
            if ((int)response.StatusCode is >= 300 and < 400) { response.Dispose(); throw new InvalidOperationException("Site redirects are not followed. Use the final canonical seed URL."); }
            if (response.Content.Headers.ContentEncoding.Any(e => !e.Equals("identity", StringComparison.OrdinalIgnoreCase))) {
                response.Dispose(); throw new InvalidOperationException("Site resources must use the uncompressed identity representation.");
            }
            if (response.Content.Headers.ContentRange?.Length > policy._resourceLimit || response.Content.Headers.ContentLength > policy._resourceLimit) {
                response.Dispose(); throw new InvalidOperationException("Site resource exceeds the per-file byte limit.");
            }
            if (request.Method != HttpMethod.Head) {
                if (response.Content.Headers.ContentLength > policy._resourceLimit) { response.Dispose(); throw new InvalidOperationException("Site resource exceeds the per-file byte limit."); }
                response.Content = new BudgetContent(response.Content, policy, policy._resourceLimit);
            }
            return response;
        }
    }
    private sealed class BudgetContent : HttpContent
    {
        private readonly HttpContent _inner;
        private readonly SiteTransferPolicy _policy;
        private readonly long _limit;
        public BudgetContent(HttpContent inner, SiteTransferPolicy policy, long limit)
        {
            _inner = inner; _policy = policy; _limit = limit;
            foreach (var header in inner.Headers) Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        protected override bool TryComputeLength(out long length) { length = _inner.Headers.ContentLength ?? -1; return length >= 0; }
        protected override async Task<Stream> CreateContentReadStreamAsync() => new BudgetStream(await _inner.ReadAsStreamAsync(), _policy, _limit);
        protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken ct) => new BudgetStream(await _inner.ReadAsStreamAsync(ct), _policy, _limit);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context) { using var input = await CreateContentReadStreamAsync(); await input.CopyToAsync(stream); }
        protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }
    }
    private sealed class BudgetStream(Stream inner, SiteTransferPolicy policy, long limit) : Stream
    {
        private long _read;
        private int Count(int count)
        {
            _read += count;
            if (Interlocked.Add(ref policy._remaining, -count) < 0 || _read > limit) throw new IOException("Site response-byte budget exhausted.");
            return count;
        }
        private int Allow(int requested) {
            var remaining = Math.Min(limit - _read, Interlocked.Read(ref policy._remaining));
            if (remaining < 0) throw new IOException("Site response-byte budget exhausted.");
            return (int)Math.Min(requested, Math.Min(int.MaxValue, remaining + 1)); // at most one overflow-detection byte
        }
        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, Allow(count)));
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => Count(await inner.ReadAsync(buffer[..Allow(buffer.Length)], ct));
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => Count(await inner.ReadAsync(buffer.AsMemory(offset, Allow(count)), ct));
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
