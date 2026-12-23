namespace Rapid.Core;

/// <summary>Shared table ordering. Unknown sizes always follow known sizes; ties are deterministic.</summary>
public static class DownloadOrdering
{
    public static string Normalize(string? sort) => sort is "Newest" or "Oldest" or "Name" or "NameDescending" or "Size" or "Smallest" or "Type" or "TypeDescending" ? sort : "Newest";
    public static IEnumerable<DownloadItem> Apply(IEnumerable<DownloadItem> items, string? sort)
    {
        IOrderedEnumerable<DownloadItem> ordered = Normalize(sort) switch {
            "Oldest" => items.OrderBy(i => i.Added),
            "Name" => items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase),
            "NameDescending" => items.OrderByDescending(i => i.Name, StringComparer.OrdinalIgnoreCase),
            "Size" => items.OrderBy(i => !i.TotalBytes.HasValue).ThenByDescending(i => i.TotalBytes),
            "Smallest" => items.OrderBy(i => !i.TotalBytes.HasValue).ThenBy(i => i.TotalBytes),
            "Type" => items.OrderBy(i => i.Category, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase),
            "TypeDescending" => items.OrderByDescending(i => i.Category, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase),
            _ => items.OrderByDescending(i => i.Added)
        };
        return ordered.ThenBy(i => i.Id, StringComparer.Ordinal);
    }
    public static string ToggleColumn(string column, string? current) => column switch {
        "Date" => current == "Newest" ? "Oldest" : "Newest",
        "Size" => current == "Size" ? "Smallest" : "Size",
        "Name" => current == "Name" ? "NameDescending" : "Name",
        "Type" => current == "Type" ? "TypeDescending" : "Type",
        _ => Normalize(current)
    };
    public static string Label(string? sort) => Normalize(sort) switch {
        "Oldest" => "Oldest first", "Name" => "Name A–Z", "NameDescending" => "Name Z–A",
        "Size" => "Largest first", "Smallest" => "Smallest first", "Type" => "File type A–Z", "TypeDescending" => "File type Z–A", _ => "Newest first"
    };
}
