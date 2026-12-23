using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;

namespace Rapid.App.Services;

/// <summary>Theme-readable surface even if DWM momentarily supplies the opposite material.</summary>
internal static class WindowSurface
{
    public static void Apply(FrameworkElement root, bool material, bool active, bool acrylic = false)
    {
        var highContrast = Rapid.App.Services.AccessibilityState.IsHighContrast;
        var policy = WindowSurfacePolicy.For(root.RequestedTheme == ElementTheme.Light, material, active);
        var color = highContrast
            ? new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Background)
            : Microsoft.UI.ColorHelper.FromArgb(policy.Alpha, policy.Tone, policy.Tone, policy.Tone);
        // Acrylic already has an explicit tint; let its native blur show through.
        // Mica keeps the stronger guard against opposite-theme active surfaces.
        if (!highContrast && material && active && acrylic) color.A = 48;
        var brush = new SolidColorBrush(color);
        if (root is Panel panel) panel.Background = brush;
        else if (root is Border border) border.Background = brush;
        else if (root is Control control) control.Background = brush;
    }
}
