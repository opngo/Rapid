using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rapid.Core;

public sealed record SiteMirrorOptions(Uri Start, string Directory, int MaxPages = 20, int MaxDepth = 2, int MaxFiles = 500);
public sealed record SiteMirrorResult(int Pages, int Files, int Skipped, string IndexPath, bool Truncated);

/// <summary>Bounded static HTML/CSS mirror. Transfer is supplied by the host's DownloadService;
/// no second downloader, browser execution, forms, credentials, or cross-origin traversal.</summary>
public static class SiteMirror
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
    private const string Attribute = "(?<prefix>\\b(?:href|src|poster)\\s*=\\s*)(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)'|(?<value>[^\\s>]+))";
    private const string CssUrl = "(?<prefix>url\\(\\s*)(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)'|(?<value>[^\\s)]+))\\s*\\)";
    private const string CssImport = "(?<prefix>@import\\s+)(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)')";
    private sealed record Resource(Uri Url, string RelativePath, int Depth, bool Html, bool Css);
    internal sealed record Link(string Value, bool Page);
    internal static IEnumerable<Link> Links(string text, bool css)
    {
        if (css) {
            foreach (var pattern in new[] { CssUrl, CssImport })
                foreach (Match m in Regex.Matches(text, pattern, Flags, Timeout)) yield return new(m.Groups["value"].Value, false);
            yield break;
        }
        text = Regex.Replace(text, @"<!--.*?-->|(<script\b[^>]*>).*?</script\s*>", m => m.Groups[1].Value, Flags, Timeout);
        foreach (Match tag in Regex.Matches(text, @"<(?:a|link|img|script|source|video|audio|iframe|input)\b[^>]*>", Flags, Timeout)) {
            // Scripts are downloaded as opaque assets only. Inline script text is never parsed.
            foreach (Match attr in Regex.Matches(tag.Value, Attribute, Flags, Timeout))
                yield return new(WebUtility.HtmlDecode(attr.Groups["value"].Value), Regex.IsMatch(tag.Value, @"^<(?:a|iframe)\s", Flags, Timeout));
            foreach (Match set in Regex.Matches(tag.Value, "\\bsrcset\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')", Flags, Timeout))
                foreach (var candidate in (set.Groups[1].Success ? set.Groups[1].Value : set.Groups[2].Value).Split(','))
                    if (candidate.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() is { } value)
                        yield return new(WebUtility.HtmlDecode(value), false);
        }
        foreach (Match style in Regex.Matches(text, @"<style\b[^>]*>(.*?)</style\s*>", Flags, Timeout))
            foreach (var link in Links(style.Groups[1].Value, true)) yield return link;
        foreach (Match style in Regex.Matches(text, "\\bstyle\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')", Flags, Timeout))
            foreach (var link in Links(WebUtility.HtmlDecode(style.Groups[1].Success ? style.Groups[1].Value : style.Groups[2].Value), true)) yield return link;
    }
    internal static string LocalName(Uri uri, bool html)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri))).ToLowerInvariant()[..24];
        var name = FilePaths.SafeName(Uri.UnescapeDataString(uri.AbsolutePath.Split('/').LastOrDefault() ?? ""));
        name = Regex.Replace(name, "[^a-zA-Z0-9._-]", "_", RegexOptions.CultureInvariant, Timeout);
        if (name.Length > 60) name = name[..60];
        if (name.Length == 0) name = "index";
        if (html && !name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) name += ".html";
        return (html ? "pages/" : "assets/") + hash + "-" + name;
    }
    internal static string Rewrite(string text, Uri page, string relativePath, IReadOnlyDictionary<string, string> saved, bool css)
    {
        string Local(string value, bool htmlEncode)
        {
            var decoded = htmlEncode ? WebUtility.HtmlDecode(value) : value;
            if (decoded.StartsWith('#') || !Uri.TryCreate(page, decoded, out var url) || SiteExplorer.Normalize(url) is not { } normalized
                || !saved.TryGetValue(normalized.AbsoluteUri, out var path)) return value;
            var relative = Path.GetRelativePath(Path.GetDirectoryName(relativePath) ?? ".", path).Replace('\\', '/');
            var result = relative + url.Fragment;
            return htmlEncode ? WebUtility.HtmlEncode(result) : result;
        }
        string RewriteCss(string value) {
            value = Regex.Replace(value, CssUrl, m => m.Groups["prefix"].Value + "\"" + Local(m.Groups["value"].Value, false) + "\")", Flags, Timeout);
            return Regex.Replace(value, CssImport, m => m.Groups["prefix"].Value + "\"" + Local(m.Groups["value"].Value, false) + "\"", Flags, Timeout);
        }
        if (css) return RewriteCss(text);
        // A remote base tag would redirect all rewritten relative links back online.
        text = Regex.Replace(text, @"<base\b[^>]*>", "", Flags, Timeout);
        text = Regex.Replace(text, @"<(?:a|link|img|script|source|video|audio|iframe|input)\b[^>]*>", tag => {
            var result = Regex.Replace(tag.Value, Attribute, m => m.Groups["prefix"].Value + "\"" + Local(m.Groups["value"].Value, true) + "\"", Flags, Timeout);
            return Regex.Replace(result, "(?<prefix>\\bsrcset\\s*=\\s*)(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)')", m => {
                var candidates = m.Groups["value"].Value.Split(',').Select(part => {
                    var bits = part.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    return bits.Length == 0 ? "" : Local(bits[0], true) + (bits.Length > 1 ? " " + string.Join(' ', bits.Skip(1)) : "");
                });
                return m.Groups["prefix"].Value + "\"" + string.Join(", ", candidates) + "\"";
            }, Flags, Timeout);
        }, Flags, Timeout);
        text = Regex.Replace(text, @"(<style\b[^>]*>)(.*?)(</style\s*>)", m => m.Groups[1].Value + RewriteCss(m.Groups[2].Value) + m.Groups[3].Value, Flags, Timeout);
        return Regex.Replace(text, "(?<prefix>\\bstyle\\s*=\\s*)(?:\"(?<value>[^\"]*)\"|'(?<value>[^']*)')", m => m.Groups["prefix"].Value + "\"" + WebUtility.HtmlEncode(RewriteCss(WebUtility.HtmlDecode(m.Groups["value"].Value))) + "\"", Flags, Timeout);
    }
    public static async Task<SiteMirrorResult> MirrorAsync(SiteMirrorOptions options, HttpClient publicClient,
        Func<Uri, string, CancellationToken, Task<string>> transfer, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var start = SiteExplorer.Normalize(options.Start) ?? throw new ArgumentException("Use a public HTTP(S) canonical seed URL without credentials or a custom port.");
        if (options.MaxPages is < 1 or > 100 || options.MaxDepth is < 0 or > 4 || options.MaxFiles is < 1 or > 2000 || options.MaxFiles < options.MaxPages)
            throw new ArgumentException("Use 1–100 pages, depth 0–4 and pages–2000 total files.");
        var output = Path.GetFullPath(options.Directory);
        for (var dir = new DirectoryInfo(output); dir is not null; dir = dir.Parent)
            if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Mirror destination must not contain symbolic links or junctions.");
        Directory.CreateDirectory(output);
        if (Directory.EnumerateFileSystemEntries(output).Any(p => Path.GetFileName(p) != ".rapid-cli.lock"))
            throw new IOException("Mirror output must be empty; use a new folder to avoid overwriting local data.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromMinutes(10)); var ct = timeout.Token;
        var origin = start.GetLeftPart(UriPartial.Authority); var root = start.AbsolutePath[..(start.AbsolutePath.LastIndexOf('/') + 1)];
        using var response = await publicClient.GetAsync(origin + "/robots.txt", HttpCompletionOption.ResponseHeadersRead, ct);
        string robots = "";
        if (response.StatusCode != HttpStatusCode.NotFound) {
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(ct); using var bytes = new MemoryStream(); var buffer = new byte[8192];
            while (true) { var n = await input.ReadAsync(buffer, ct); if (n == 0) break; if (bytes.Length + n > 256 * 1024) throw new IOException("robots.txt exceeds 256 KiB."); bytes.Write(buffer, 0, n); }
            robots = Encoding.UTF8.GetString(bytes.ToArray());
        }
        var delay = 1d;
        foreach (var line in robots.Split('\n')) { var parts = line.Split(':', 2); if (parts.Length == 2 && parts[0].Trim().Equals("crawl-delay", StringComparison.OrdinalIgnoreCase) && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && double.IsFinite(d)) delay = Math.Max(delay, Math.Clamp(d, 1, 120)); }
        var queue = new Queue<Resource>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var saved = new Dictionary<string, string>(StringComparer.Ordinal);
        var parsed = new List<Resource>(); var pages = 0; var pagePlans = 0; var skipped = 0; var truncated = false;
        Enqueue(start, 0, true);
        while (queue.Count > 0) {
            ct.ThrowIfCancellationRequested(); var resource = queue.Dequeue();
            await Task.Delay(TimeSpan.FromSeconds(delay), ct);
            progress?.Report($"Mirroring {saved.Count + 1}/{options.MaxFiles}: {resource.Url.AbsolutePath}");
            var target = Path.Combine(output, resource.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            var actual = await transfer(resource.Url, target, ct);
            if (!Path.GetFullPath(actual).Equals(Path.GetFullPath(target), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new IOException("Mirror output name changed; refusing to publish incorrect local links.");
            saved.Add(resource.Url.AbsoluteUri, resource.RelativePath);
            if (!resource.Html && !resource.Css) continue;
            if (new FileInfo(actual).Length > 2 * 1024 * 1024) { skipped++; continue; }
            var text = await File.ReadAllTextAsync(actual, ct); parsed.Add(resource); if (resource.Html) pages++;
            foreach (var link in Links(text, resource.Css).Take(4000)) {
                if (string.IsNullOrWhiteSpace(link.Value) || link.Value.StartsWith('#')) continue;
                if (!Uri.TryCreate(resource.Url, link.Value, out var url)) continue;
                var ext = Path.GetExtension(url.AbsolutePath).ToLowerInvariant();
                var isPage = link.Page && ext is "" or ".html" or ".htm" or ".xhtml";
                if (isPage && resource.Depth >= options.MaxDepth) { truncated = true; continue; }
                Enqueue(url, isPage ? resource.Depth + 1 : resource.Depth, isPage);
            }
        }
        foreach (var resource in parsed) {
            var path = Path.Combine(output, resource.RelativePath);
            var text = await File.ReadAllTextAsync(path, ct);
            AtomicFile.WriteAllText(path, Rewrite(text, resource.Url, resource.RelativePath, saved, resource.Css));
            FilePaths.MarkFromInternet(path, resource.Url.AbsoluteUri, null);
        }
        var index = Path.Combine(output, "index.html");
        if (saved.TryGetValue(start.AbsoluteUri, out var first)) {
            // Redirect rather than copy: relative asset links stay relative to pages/.
            AtomicFile.WriteAllText(index, "<!doctype html><meta charset=\"utf-8\"><title>rapid offline mirror</title><meta http-equiv=\"refresh\" content=\"0;url=" + WebUtility.HtmlEncode(first) + "\"><a href=\"" + WebUtility.HtmlEncode(first) + "\">Open offline mirror</a>");
        } else throw new IOException("The seed page was excluded by robots.txt.");
        FilePaths.MarkFromInternet(index, start.AbsoluteUri, null);
        AtomicFile.WriteAllText(Path.Combine(output, "rapid-mirror.json"), JsonSerializer.Serialize(new { Seed = start.AbsoluteUri, Pages = pages, Files = saved, Skipped = skipped, Truncated = truncated }, new JsonSerializerOptions { WriteIndented = true }));
        return new(pages, saved.Count, skipped, index, truncated);
        void Enqueue(Uri url, int depth, bool html) {
            if (SiteExplorer.Normalize(url) is not { } normalized || normalized.GetLeftPart(UriPartial.Authority) != origin
                || html && !normalized.AbsolutePath.StartsWith(root, StringComparison.Ordinal) || !SiteExplorer.RobotsAllowed(robots, normalized.PathAndQuery)) { skipped++; return; }
            if (!seen.Add(normalized.AbsoluteUri)) return;
            if (seen.Count > options.MaxFiles || html && pagePlans >= options.MaxPages) { truncated = true; return; }
            if (html) pagePlans++;
            queue.Enqueue(new(normalized, LocalName(normalized, html), depth, html, !html && normalized.AbsolutePath.EndsWith(".css", StringComparison.OrdinalIgnoreCase)));
        }
    }
}
