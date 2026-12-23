namespace Rapid.Core;

/// <summary>Allowlisted yt-dlp switches: never accept arbitrary extra command text.</summary>
public static class MediaPreferences
{
    public static MediaFormat? Preferred(IEnumerable<MediaFormat> formats, AppSettings settings)
    {
        var list = formats.ToArray();
        var video = list.Where(f => !f.AudioOnly && (settings.VideoQuality <= 0 || f.Height is { } height && height <= settings.VideoQuality)).ToArray();
        if (video.Length == 0) video = list.Where(f => !f.AudioOnly).ToArray();
        bool Codec(MediaFormat f) => settings.VideoCodec switch {
            "h264" => f.VideoCodec?.StartsWith("avc", StringComparison.OrdinalIgnoreCase) == true || f.VideoCodec?.StartsWith("h264", StringComparison.OrdinalIgnoreCase) == true,
            "av1" => f.VideoCodec?.StartsWith("av01", StringComparison.OrdinalIgnoreCase) == true || f.VideoCodec?.StartsWith("av1", StringComparison.OrdinalIgnoreCase) == true,
            "vp9" => f.VideoCodec?.StartsWith("vp9", StringComparison.OrdinalIgnoreCase) == true,
            _ => false
        };
        return video.OrderByDescending(f => f.Height ?? 0).ThenByDescending(Codec).ThenByDescending(f => f.Size ?? 0).FirstOrDefault() ?? list.FirstOrDefault();
    }
    public static IReadOnlyList<string> Mp3Arguments => ["-f", "bestaudio/best", "--extract-audio", "--audio-format", "mp3"];
    public static IReadOnlyList<string> Arguments(AppSettings settings, bool formatChosen, bool download)
    {
        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(settings.YtCookieFile)) args.AddRange(["--cookies", Path.GetFullPath(settings.YtCookieFile)]);
        if (!download) return args;
        if (!formatChosen) {
            var height = settings.VideoQuality is 360 or 480 or 720 or 1080 or 1440 or 2160 ? $"[height<={settings.VideoQuality}]" : "";
            args.AddRange(["-f", $"bestvideo{height}+bestaudio/best{height}"]);
            if (settings.VideoCodec is "h264" or "vp9" or "av1") args.AddRange(["-S", $"vcodec:{settings.VideoCodec}"]);
        }
        if (settings.AudioQuality is "128K" or "192K" or "256K" or "320K") args.AddRange(["--audio-quality", settings.AudioQuality]);
        else args.AddRange(["--audio-quality", "0"]);
        args.Add(settings.EmbedMetadata ? "--embed-metadata" : "--no-embed-metadata");
        args.Add(settings.EmbedChapters ? "--embed-chapters" : "--no-embed-chapters");
        return args;
    }
}
