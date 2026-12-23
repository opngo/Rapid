using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;

namespace Rapid.App.Dialogs;

public sealed partial class SettingsDialog
{
    private readonly ComboBox _appearanceTheme = new();
    private readonly ComboBox _backdropMode = new();
    private readonly ComboBox _density = new();
    private readonly Slider _progressOpacity = new() { Width = 160, Minimum = 8, Maximum = 65, StepFrequency = 1 };
    private readonly Slider _acrylicTint = new() { Width = 160, Minimum = 0, Maximum = 100, StepFrequency = 1 };
    private readonly Slider _acrylicLuminosity = new() { Width = 160, Minimum = 0, Maximum = 100, StepFrequency = 1 };
    private readonly ToggleSwitch _rememberSize = new();
    private readonly ComboBox _torrentOrder = new();
    private readonly ToggleSwitch _torrentDht = new();
    private readonly NumberBox _torrentConnections = new() { Minimum = 5, Maximum = 500 };
    private readonly NumberBox _torrentDown = new() { Minimum = 0, Maximum = 1048576 };
    private readonly NumberBox _torrentUp = new() { Minimum = 0, Maximum = 1048576 };

    private IEnumerable<UIElement> BuildAppearance()
    {
        foreach (var value in new[] { "System", "Light", "Dark" }) _appearanceTheme.Items.Add(value);
        foreach (var value in new[] { "None", "Mica", "MicaAlt", "Acrylic", "Dark Acrylic" }) _backdropMode.Items.Add(value);
        _appearanceTheme.SelectedItem = _settings.AppearanceTheme;
        _backdropMode.SelectedItem = _settings.BackdropMode;
        _density.ItemsSource = new[] { "Compressed", "Compact", "Comfortable", "Spacious" }; _density.SelectedItem = _settings.RowDensity;
        _progressOpacity.Value = _settings.ProgressTintOpacity * 100; _acrylicTint.Value = _settings.AcrylicTintOpacity * 100;
        _acrylicLuminosity.Value = _settings.AcrylicLuminosityOpacity * 100; _rememberSize.IsOn = _settings.RememberWindowSize;
        yield return GroupTitle("Appearance");
        yield return Card(Row("Theme", "Applies when you save settings.", _appearanceTheme),
            Row("Window material", "Dark Acrylic uses a dark theme and stronger tint. None is opaque. Windows may disable effects for accessibility, battery saving or unsupported hardware.", _backdropMode));
        yield return Card(Row("Row density", null, _density), Row("Progress fill strength", "Percentage tint; completed rows stay clear.", _progressOpacity),
            Row("Remember window size", "Restores the last normal window dimensions on next launch.", _rememberSize));
        foreach (var element in BuildTableCustomization()) yield return element;
        foreach (var control in BuildTransferVisuals()) yield return control;
        yield return GroupTitle("Desktop Acrylic");
        yield return Card(Row("Tint opacity", "Lower values reveal more of the material.", _acrylicTint),
            Row("Luminosity opacity", "Adjusts the brightness layer of the native blur.", _acrylicLuminosity));
        yield return Hint(Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported()
            ? "Native Acrylic is supported. Enable Windows Settings → Accessibility → Visual effects → Transparency effects. Battery saver, Remote Desktop, inactive windows and system policy can make the material opaque. Changes apply on Save."
            : "Native Acrylic is unavailable on this system. Rapid uses an opaque fallback.");
        yield return Hint("Mica uses the desktop wallpaper; MicaAlt is the stronger alternative. Acrylic blurs the surface behind the window. These are native system materials, not simulated CSS effects.");
        var reset = new Button { Content = "Restore appearance defaults" };
        reset.Click += (_, _) => {
            _appearanceTheme.SelectedItem = "Dark"; _backdropMode.SelectedItem = "MicaAlt";
            _density.SelectedItem = "Comfortable"; _progressOpacity.Value = 24;
            ResetTableCustomization();
            _selectionStrength.Value = Rapid.Core.SelectionHighlight.DefaultOpacity * 100;
            _acrylicTint.Value = 45; _acrylicLuminosity.Value = 25; _rememberSize.IsOn = true;
        };
        yield return reset;
    }
    private IEnumerable<UIElement> BuildTorrents()
    {
        _torrentOrder.ItemsSource = new[] { "Rarest first", "Sequential", "Random" };
        _torrentOrder.SelectedIndex = (int)_settings.TorrentDefaultOrder;
        _torrentDht.IsOn = _settings.TorrentDht;
        _torrentConnections.Value = _settings.TorrentMaxConnections;
        _torrentDown.Value = _settings.TorrentDownloadLimit / 1024;
        _torrentUp.Value = _settings.TorrentUploadLimit / 1024;
        yield return GroupTitle("Native BitTorrent");
        yield return Hint("Runs inside Rapid using MonoTorrent. Paste a magnet or .torrent URL, or open a torrent file from the plus menu. No qBittorrent or separate service is needed. Settings apply to newly started sessions.");
        yield return Card(Row("Default piece order", null, _torrentOrder),
            Row("DHT peer discovery", "Private torrent restrictions are enforced by the engine.", _torrentDht),
            Row("Connections per torrent", null, _torrentConnections),
            Row("Download cap (KiB/s)", "Per torrent; 0 means unlimited. Separate from the HTTP cap.", _torrentDown),
            Row("Upload cap (KiB/s)", "Per torrent; 0 means unlimited.", _torrentUp));
        yield return Hint("Torrents upload while downloading and stop after completion. The app must remain running. Native torrent sockets are direct, not routed through a system HTTP proxy; manual proxy configurations are refused. For anonymity requirements, do not use this engine without an independently configured network policy.");
    }
}
