using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Rapid.App.Services;

/// <summary>Native Acrylic with explicit app-theme tint and inactive/system fallback colors.</summary>
public sealed class RapidAcrylicBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    public float Tint { get; init; } = .45f;
    public float Luminosity { get; init; } = .25f;
    private SystemBackdropConfiguration? _configuration;
    public ElementTheme Theme { get; init; } = ElementTheme.Dark;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        if (!DesktopAcrylicController.IsSupported()) return;
        _controller = new DesktopAcrylicController();
        ApplyConfiguration(target, root);
        _controller.AddSystemBackdropTarget(target);
    }
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnDefaultSystemBackdropConfigurationChanged(target, root);
        ApplyConfiguration(target, root);
    }
    private void ApplyConfiguration(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        if (_controller is null) return;
        var source = GetDefaultSystemBackdropConfiguration(target, root);
        // Never modify/pass the framework-owned mutable configuration. XAML can update
        // its Theme after this callback. Keep our own explicit app-theme configuration.
        var configuration = _configuration ??= new SystemBackdropConfiguration();
        configuration.IsInputActive = source.IsInputActive;
        var theme = Theme == ElementTheme.Default ? (root.Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Dark : Theme;
        configuration.Theme = theme == ElementTheme.Light ? SystemBackdropTheme.Light : SystemBackdropTheme.Dark;
        // Preserve IsInputActive and high-contrast policy. Inactive Acrylic may become
        // solid by OS design, but must use our theme rather than a white default.
        _controller.SetSystemBackdropConfiguration(configuration);
        if (!configuration.IsHighContrast) {
            var color = theme == ElementTheme.Light
                ? Microsoft.UI.ColorHelper.FromArgb(255, 243, 243, 243)
                : Microsoft.UI.ColorHelper.FromArgb(255, 32, 32, 32);
            _controller.TintColor = color;
            _controller.FallbackColor = color;
            _controller.TintOpacity = Math.Clamp(Tint, 0, 1);
            _controller.LuminosityOpacity = Math.Clamp(Luminosity, 0, 1);
        }
    }
    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        _controller?.RemoveSystemBackdropTarget(target); _controller?.Dispose(); _controller = null; _configuration = null;
        base.OnTargetDisconnected(target);
    }
}
