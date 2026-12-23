namespace Rapid.Core;

public sealed class DownloadColumn
{
    public string Key { get; set; } = "Name";
    public bool Visible { get; set; } = true;
    public double Width { get; set; } = 110;
}

public static class TableAppearance
{
    public static readonly string[] Keys = ["Name", "Size", "Speed", "Date", "Status", "ETA", "Type", "Source", "Uploaded", "Upload speed"];
    public static List<DownloadColumn> Defaults() => Keys.Select(k => new DownloadColumn {
        Key = k, Visible = k is "Name" or "Size" or "Speed" or "Date", Width = k == "Date" ? 145 : k == "Name" ? 240 : 110
    }).ToList();
    public static List<DownloadColumn> Normalize(IEnumerable<DownloadColumn>? columns)
    {
        var result = new List<DownloadColumn>();
        foreach (var c in columns ?? Defaults()) {
            if (c is null || !Keys.Contains(c.Key) || result.Any(x => x.Key == c.Key)) continue;
            result.Add(new DownloadColumn { Key = c.Key, Visible = c.Key == "Name" || c.Visible,
                Width = double.IsFinite(c.Width) ? Math.Clamp(c.Width, 65, 400) : 110 });
        }
        foreach (var c in Defaults()) if (!result.Any(x => x.Key == c.Key)) result.Add(c);
        return result;
    }
}

/// <summary>One source for container, content padding and fitted icon dimensions.</summary>
public readonly record struct TableRowMetrics(double Height, double VerticalPadding, double IconSize)
{
    public static TableRowMetrics ForDensity(string? density) => density switch {
        "Compressed" => new(30, 0, 20),
        "Compact" => new(40, 4, 24),
        "Spacious" => new(60, 14, 28),
        _ => new(48, 8, 28)
    };
}

/// <summary>Two repeating translucent neutral overlays; native material remains visible.</summary>
public static class TableStripes
{
    public const double DefaultOpacity = .02;
    public static byte OverlayAlpha(int index, double strength)
        => (Math.Max(0, index) & 1) == 0 ? (byte)0
            : (byte)Math.Round((double.IsFinite(strength) ? Math.Clamp(strength, 0, .15) : DefaultOpacity) * 255);

}
