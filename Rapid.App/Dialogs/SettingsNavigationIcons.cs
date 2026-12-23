using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Rapid.App.Dialogs;

/// <summary>Use Windows' designed-at-size outline glyphs for navigation, not SVG path conversion.</summary>
internal static class SettingsNavigationIcons
{
    private static readonly IReadOnlyDictionary<string, string> Glyphs = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Downloads"] = "\uE896",
        ["Network"] = "\uE774",
        ["Browser"] = "\uE737",
        ["Capture rules"] = "\uE71C",
        ["Sign-ins"] = "\uE77B",
        ["System"] = "\uE770",
        ["Components"] = "\uEA86",
        ["Appearance"] = "\uE790",
        ["Torrents"] = "\uE968",
        ["Keyboard"] = "\uE765",
        ["YouTube & audio"] = "\uE714",
        ["arXiv"] = "\uE82D",
        ["GitHub & Hugging Face"] = "\uE943",
        ["Command line & storage"] = "\uE756",
        ["Experimental"] = "\uE9E9",
        ["About"] = "\uE946",
    };

    public static FontIcon Create(string title)
    {
        var icon = new FontIcon {
            Glyph = Glyphs.TryGetValue(title, out var glyph) ? glyph : "\uE713",
            FontFamily = new FontFamily("Segoe Fluent Icons"), FontSize = 18,
            Width = 20, Height = 20, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return icon;
    }
}
