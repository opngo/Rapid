using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Rapid.Core;

public sealed record SiteExplorerOptions(Uri Start, string Extensions = "jpg,png,pdf,zip", int MaxPages = 10, int MaxDepth = 1);
public sealed record SiteExplorerResult(string[] Files, int Pages, string[] Notes, double CrawlDelaySeconds = 1);

/// <summary>Explicit, bounded same-origin discovery. Never executes scripts or downloads discovered files.</summary>
public static class SiteExplorer
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);
    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return !(b[0] is 0 or 10 or 127 || b[0] >= 224 || b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 192 && (b[1] == 168 || b[1] == 0 || b[1] == 2) || b[0] == 100 && b[1] >= 64 && b[1] <= 127 || b[0] == 198 && (b[1] is 18 or 19 or 51) || b[0] == 203 && b[1] == 0 && b[2] == 113);
        // Only ordinary global unicast; exclude documentation, transition and local ranges.
        return b.Length == 16 && !(b[0] == 0x3f && (b[1] & 0xf0) == 0xf0) && (b[0] & 0xe0) == 0x20 && !(b[0] == 0x20 && b[1] == 0x01 && (b[2] < 0x20 || b[2] == 0x0d && b[3] == 0xb8)) && !(b[0] == 0x20 && b[1] == 0x02);
    }
    internal static HttpClient CreateClient(Func<HttpMessageHandler, HttpMessageHandler>? wrap = null)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false, Credentials = null, AutomaticDecompression = DecompressionMethods.None };
        handler.ConnectCallback = async (context, token) => {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
            if (addresses.Length == 0 || addresses.Any(a => !IsPublicAddress(a))) throw new HttpRequestException("Crawler destination must resolve only to public addresses.");
            // Connect to a validated IP, not the hostname: DNS cannot change between validation and connect.
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            try { await socket.ConnectAsync(new IPEndPoint(addresses[0], context.DnsEndPoint.Port), token); return new NetworkStream(socket, ownsSocket: true); }
            catch { socket.Dispose(); throw; }
        };
        var client = new HttpClient(wrap?.Invoke(handler) ?? handler) { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("RapidSiteExplorer/1.6.9"); return client;
    }
    public static async Task<SiteExplorerResult> DiscoverAsync(SiteExplorerOptions options, IProgress<string>? progress = null, CancellationToken token = default)
    {
        using var client = CreateClient();
        return await DiscoverAsync(options, client, progress, token);
    }
    internal static async Task<SiteExplorerResult> DiscoverAsync(SiteExplorerOptions options, HttpClient client, IProgress<string>? progress, CancellationToken token)
    {
        var start = Normalize(options.Start);
        if (start is null) throw new ArgumentException("Use a public HTTP(S) URL without credentials or a nonstandard port.");
        var extensions = options.Extensions.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(s => s.TrimStart('.').ToLowerInvariant()).ToHashSet();
        if (extensions.Count == 0 || extensions.Count > 32 || extensions.Any(e => !Regex.IsMatch(e, "^[a-z0-9]{1,12}$", RegexOptions.CultureInvariant, RegexTimeout))) throw new ArgumentException("Enter 1–32 comma-separated extensions.");
        var root = start.AbsolutePath[..(start.AbsolutePath.LastIndexOf('/') + 1)];
        var queue = new Queue<(Uri Url, int Depth)>(); queue.Enqueue((start, 0));
        var seen = new HashSet<string>(StringComparer.Ordinal) { start.AbsoluteUri }; var files = new HashSet<string>(StringComparer.Ordinal); var notes = new List<string>();
        var maxPages = Math.Clamp(options.MaxPages, 1, 50); var depth = Math.Clamp(options.MaxDepth, 0, 3); var pages = 0; var budget = 10 * 1024 * 1024; var accessStopped = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromMinutes(2)); var ct = timeout.Token;
        var robotsUrl = new Uri(start.GetLeftPart(UriPartial.Authority) + "/robots.txt");
        string robots;
        try { robots = await Read(robotsUrl, false, allowMissing: true); }
        catch (HttpRequestException) { return new([], 0, ["robots.txt could not be read; discovery stopped conservatively."]); }
        var delaySeconds = 1d;
        foreach (var line in robots.Split('\n')) { var parts = line.Split(':', 2); if (parts.Length == 2 && parts[0].Trim().Equals("crawl-delay", StringComparison.OrdinalIgnoreCase) && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var delay) && double.IsFinite(delay)) delaySeconds = Math.Max(delaySeconds, Math.Clamp(delay, 1, 120)); }
        while (queue.Count > 0 && pages < maxPages && files.Count < 2000 && budget > 0) {
            ct.ThrowIfCancellationRequested(); var (url, level) = queue.Dequeue();
            if (!RobotsAllowed(robots, url.PathAndQuery)) { notes.Add("Skipped a robots-restricted page."); continue; }
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), ct); progress?.Report($"Reading page {pages + 1}/{maxPages}: {url.AbsolutePath}");
            string html;
            try { html = await Read(url, true, false); }
            catch (HttpRequestException) { if (accessStopped) { notes.Add("Discovery stopped on an authentication, access or rate-limit response."); break; } notes.Add("A page was unavailable, redirected or not HTML; skipped."); continue; }
            pages++;
            foreach (var link in ExtractLinks(html, url).Take(4000)) {
                if (link.GetLeftPart(UriPartial.Authority) != start.GetLeftPart(UriPartial.Authority) || !link.AbsolutePath.StartsWith(root, StringComparison.Ordinal) || !RobotsAllowed(robots, link.PathAndQuery)) continue;
                var extension = Path.GetExtension(link.AbsolutePath).TrimStart('.').ToLowerInvariant();
                if (extensions.Contains(extension)) { if (files.Count < 2000) files.Add(link.AbsoluteUri); }
                else if (level < depth && extension is "" or "html" or "htm" && seen.Count < 500 && seen.Add(link.AbsoluteUri)) queue.Enqueue((link, level + 1));
            }
        }
        if (queue.Count > 0 || files.Count >= 2000) notes.Add("Discovery budget reached; results may be incomplete.");
        return new(files.Order(StringComparer.Ordinal).ToArray(), pages, notes.Distinct().ToArray(), delaySeconds);

        async Task<string> Read(Uri url, bool html, bool allowMissing) {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (allowMissing && response.StatusCode == HttpStatusCode.NotFound) return "";
            if ((int)response.StatusCode is 401 or 403 or 429) accessStopped = true;
            response.EnsureSuccessStatusCode(); // Redirects are never followed, including robots redirects.
            if ((int)response.StatusCode >= 300 || response.Content.Headers.ContentEncoding.Count > 0) throw new HttpRequestException("Redirected or encoded response refused.");
            if (html && response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) throw new HttpRequestException("Not HTML.");
            var limit = Math.Min(budget, html ? 1024 * 1024 : 256 * 1024);
            if (response.Content.Headers.ContentLength > limit) throw new HttpRequestException("Response exceeds budget.");
            await using var input = await response.Content.ReadAsStreamAsync(ct); using var output = new MemoryStream(); var buffer = new byte[8192];
            while (true) { var read = await input.ReadAsync(buffer, ct); if (read == 0) break; budget -= read; if (output.Length + read > limit) throw new HttpRequestException("Response exceeds budget."); output.Write(buffer, 0, read); }
            return System.Text.Encoding.UTF8.GetString(output.ToArray());
        }
    }
    /// <summary>Validate and canonicalize a public standard-port crawl address without resolving DNS.</summary>
    public static Uri? Normalize(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.AbsoluteUri.Length > 8192 || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || !uri.IsDefaultPort) return null;
        if (IPAddress.TryParse(uri.Host, out var ip) && !IsPublicAddress(ip)) return null;
        if (uri.AbsolutePath.Contains("%2f", StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath.Contains("%5c", StringComparison.OrdinalIgnoreCase) || Uri.UnescapeDataString(uri.AbsolutePath).Split('/').Any(part => part is "." or "..")) return null;
        var value = new UriBuilder(uri) { Fragment = "" }; return value.Uri;
    }
    internal static IEnumerable<Uri> ExtractLinks(string html, Uri page)
    {
        // Bounded best-effort static HTML only. Ignore base tags; never evaluate script, CSS or forms.
        html = Regex.Replace(html, @"<!--.*?-->|<(script|style)\b[^>]*>.*?</\1\s*>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase, RegexTimeout);
        var links = new List<Uri>();
        foreach (Match m in Regex.Matches(html, "<(?:a|img|source|video|audio)\\b[^>]*?\\s(?:href|src)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))", RegexOptions.IgnoreCase, RegexTimeout)) {
            var text = WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
            if (Uri.TryCreate(page, text, out var uri) && Normalize(uri) is { } normalized && !Uri.UnescapeDataString(normalized.AbsolutePath).Contains('\\')) links.Add(normalized);
            if (links.Count >= 4000) break;
        }
        return links;
    }
    internal static bool RobotsAllowed(string text, string path)
    {
        // Conservative union of wildcard and Rapid-specific groups. More restrictive than a full crawler matcher.
        var applies = false; var rulesStarted = false; var bestAllow = -1; var bestDeny = -1;
        foreach (var raw in text.Split('\n')) {
            var line = raw.Split('#')[0].Trim(); var colon = line.IndexOf(':'); if (colon < 0) continue;
            var key = line[..colon].Trim().ToLowerInvariant(); var value = line[(colon + 1)..].Trim();
            if (key == "user-agent") { if (rulesStarted) { applies = false; rulesStarted = false; } applies |= value == "*" || value.Contains("Rapid", StringComparison.OrdinalIgnoreCase); continue; }
            if (key is not ("allow" or "disallow")) continue;
            rulesStarted = true; if (!applies || value.Length == 0) continue;
            var pattern = "^" + Regex.Escape(value).Replace("\\*", ".*").Replace("\\$", "$");
            if (Regex.IsMatch(path, pattern, RegexOptions.CultureInvariant, RegexTimeout)) { if (key == "allow") bestAllow = Math.Max(bestAllow, value.Length); else bestDeny = Math.Max(bestDeny, value.Length); }
        }
        return bestDeny < 0 || bestAllow >= bestDeny;
    }
}
