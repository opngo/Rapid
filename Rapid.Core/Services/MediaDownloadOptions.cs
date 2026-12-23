namespace Rapid.Core;

/// <summary>Maps a detected media candidate to the shared download engine's options.</summary>
public static class MediaDownloadOptions
{
    public static DownloadOptions FromCandidate(
        MediaCandidate candidate,
        AppSettings settings,
        bool? startNow = null,
        string? directory = null)
    {
        // Named at download time, from the page's title, so a title that arrived after the
        // video was first seen is still used. Null leaves the name to the server.
        var titled = FileNaming.Choose(
            null, candidate.Url, candidate.PageTitle, settings.NameFrom, settings.VideoTypes);

        if (candidate.Kind == MediaKind.Site && !string.IsNullOrWhiteSpace(candidate.PageTitle))
            titled = FilePaths.SafeName(candidate.PageTitle) + "." + (candidate.Extension ?? "mp4");

        return new DownloadOptions
        {
            Directory = directory,
            FileName = titled,
            NamedFromTitle = titled is not null,
            IsStream = candidate.NeedsMuxing,
            IsSiteVideo = candidate.Kind == MediaKind.Site,
            FormatId = candidate.FormatId,
            ExactMediaFormat = candidate.ExactFormat,
            EstimatedBytes = candidate.Size,
            HlsProgramIndex = candidate.HlsProgramIndex,
            Connections = settings.DefaultConnections,
            SortByType = settings.SortByType && directory is null,
            StartNow = startNow ?? settings.StartAutomatically,
            Cookie = candidate.Cookie,
            Referrer = candidate.Referrer,
            UserAgent = candidate.UserAgent,
            Headers = candidate.Headers,
            Mime = candidate.Kind == MediaKind.Dash ? "application/dash+xml"
                : candidate.Kind == MediaKind.Hls ? "application/vnd.apple.mpegurl" : null,
        };
    }
}
