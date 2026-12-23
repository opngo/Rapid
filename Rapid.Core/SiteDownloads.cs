using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Rapid.Core;

public static partial class ArxivLinks
{
    [GeneratedRegex(@"^(?:\d{4}\.\d{4,5}|[a-z-]+(?:\.[A-Z]{2})?/\d{7})(?:v\d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();
    public static string? Id(string text)
    {
        var value = text.Trim();
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri)) {
            if (uri.Scheme != "https" || uri.Host is not ("arxiv.org" or "www.arxiv.org" or "export.arxiv.org")) return null;
            var path = uri.AbsolutePath;
            if (!path.StartsWith("/abs/") && !path.StartsWith("/pdf/")) return null;
            value = path[5..];
            if (value.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) value = value[..^4];
        }
        return Identifier().IsMatch(value) ? value : null;
    }
    public static string? TitleFromAtom(string atom)
    {
        var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000 };
        using var reader = System.Xml.XmlReader.Create(new StringReader(atom), settings);
        var doc = XDocument.Load(reader); XNamespace ns = "http://www.w3.org/2005/Atom";
        var title = doc.Root?.Element(ns + "entry")?.Element(ns + "title")?.Value;
        return string.IsNullOrWhiteSpace(title) ? null : Regex.Replace(title, @"\s+", " ").Trim();
    }
}

/// <summary>User-configured HTTPS mirrors only. No bundled/unverified third-party service.</summary>
public static class SiteAcceleration
{
    public static IReadOnlyList<string> Candidates(DownloadItem item, AppSettings settings)
    {
        var direct = new[] { item.Url };
        if (!Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Query.Length != 0
            || uri.UserInfo.Length != 0 || !string.IsNullOrEmpty(item.Cookie) || !string.IsNullOrEmpty(item.Username)
            || !string.IsNullOrEmpty(item.Referrer) || item.Headers?.Count > 0 || SiteCredentials.For(item.Url) is not null || settings.UseWindowsCredentials) return direct;
        var github = settings.GithubAcceleration && uri.Host == "github.com" && uri.AbsolutePath.Contains("/releases/download/");
        var hf = settings.HuggingFaceAcceleration && uri.Host == "huggingface.co" && uri.AbsolutePath.Contains("/resolve/");
        if (!github && !hf) return direct;
        var result = new List<string>();
        foreach (var line in (github ? settings.GithubProxySites : settings.HuggingFaceProxySites).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(8)) {
            if (!Uri.TryCreate(line, UriKind.Absolute, out var proxy) || proxy.Scheme != "https" || proxy.UserInfo.Length > 0 || proxy.Query.Length > 0 || proxy.Fragment.Length > 0 || proxy.IsLoopback) continue;
            result.Add(github ? line.TrimEnd('/') + "/" + item.Url : line.TrimEnd('/') + uri.AbsolutePath);
        }
        result.Add(item.Url); return result.Distinct().ToArray();
    }
}
