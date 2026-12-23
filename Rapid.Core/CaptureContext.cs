namespace Rapid.Core;

/// <summary>Carry browser session data only where the browser actually supplied it.</summary>
public static class CaptureContext
{
    public static HandoffRequest ForAddress(HandoffRequest capture, string address)
    {
        address = address.Trim();
        if (address == capture.Url) return capture;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var target) || target.Scheme is not ("http" or "https" or "ftp" or "magnet"))
            throw new ArgumentException("Enter a supported download address.", nameof(address));
        var sameOrigin = Uri.TryCreate(capture.Url, UriKind.Absolute, out var original)
            && SafeRedirects.SameOrigin(original, target);
        return capture with {
            Url = address,
            Cookie = sameOrigin ? capture.Cookie : null,
            Headers = sameOrigin ? capture.Headers : null,
            Referrer = sameOrigin ? capture.Referrer : null,
            FileName = null, PageTitle = null, NamedFromTitle = false,
            Size = null, Mime = null, IsStream = false,
        };
    }
}
