using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Rapid.App.Services;

/// <summary>Mica with the same explicit theme/fallback policy as Rapid Acrylic.</summary>
public sealed class RapidMicaBackdrop : SystemBackdrop
{
    private MicaController? _controller;
    private SystemBackdropConfiguration? _configuration;
    public ElementTheme Theme { get; init; } = ElementTheme.Dark;
    public bool Alternate { get; init; }
    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        if (!MicaController.IsSupported()) return;
        _controller = new MicaController { Kind = Alternate ? MicaKind.BaseAlt : MicaKind.Base };
        ApplyConfiguration(target, root); _controller.AddSystemBackdropTarget(target);
    }
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnDefaultSystemBackdropConfigurationChanged(target, root); ApplyConfiguration(target, root);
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
        _controller.SetSystemBackdropConfiguration(configuration);
        if (!configuration.IsHighContrast) {
            var color = theme == ElementTheme.Light
                ? Microsoft.UI.ColorHelper.FromArgb(255, 243, 243, 243)
                : Microsoft.UI.ColorHelper.FromArgb(255, 32, 32, 32);
            // Theme/fallback alone does not pin the active controller's material colors.
            // Apply both active tint and luminosity explicitly on every configuration change.
            _controller.TintColor = color;
            _controller.TintOpacity = .8f;
            _controller.LuminosityOpacity = .8f;
            _controller.FallbackColor = color;
        }
    }
    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        _controller?.RemoveSystemBackdropTarget(target); _controller?.Dispose(); _controller = null; _configuration = null;
        base.OnTargetDisconnected(target);
    }
}
