using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Rapid.App.Dialogs;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private bool _pasteDialogOpen;
    private Windows.UI.ViewManagement.AccessibilitySettings? _selectionContrast;
    private bool _selectionContrastSubscribed;
    private bool _appearanceClosed;
    private bool? _lastHighContrast;
    private void WatchSelectionContrast()
    {
        // This event is optional: some Windows sessions return E_ELEMENTNOTFOUND
        // (0x80070490). Neither construction nor event registration may block startup.
        Closed += (_, _) => {
            _appearanceClosed = true;
            if (_selectionContrastSubscribed && _selectionContrast is { } settings) {
                try { settings.HighContrastChanged -= SelectionContrastChanged; }
                catch (System.Runtime.InteropServices.COMException) { }
            }
            _selectionContrastSubscribed = false;
            _selectionContrast = null;
        };
        try {
            _selectionContrast = new Windows.UI.ViewManagement.AccessibilitySettings();
            _selectionContrast.HighContrastChanged += SelectionContrastChanged;
            _selectionContrastSubscribed = true;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or NotSupportedException) {
            _selectionContrast = null;
            App.Log($"Optional high-contrast notifications unavailable (0x{ex.HResult:X8}); using Win32 state and activation fallback.");
        }
    }
    private void RefreshSelectionContrastIfChanged()
    {
        if (!_appearanceClosed && _lastHighContrast != Rapid.App.Services.AccessibilityState.IsHighContrast) ApplyAppearance();
    }
    private void SelectionContrastChanged(Windows.UI.ViewManagement.AccessibilitySettings sender, object args) =>
        DispatcherQueue.TryEnqueue(RefreshSelectionContrastIfChanged);
    private void ApplyAppearance()
    {
        RootGrid.RequestedTheme = _settings.BackdropMode == "Dark Acrylic" ? ElementTheme.Dark : _settings.AppearanceTheme switch {
            "Light" => ElementTheme.Light, "Dark" => ElementTheme.Dark, _ => SystemTheme() };
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            AppWindow.TitleBar.PreferredTheme = RootGrid.RequestedTheme == ElementTheme.Light
                ? Microsoft.UI.Windowing.TitleBarTheme.Light : Microsoft.UI.Windowing.TitleBarTheme.Dark;
        SystemBackdrop = _settings.BackdropMode switch {
            "Dark Acrylic" when Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported() => new Rapid.App.Services.RapidAcrylicBackdrop { Theme = ElementTheme.Dark, Tint = .8f, Luminosity = .65f },
            "Acrylic" when Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported() => new Rapid.App.Services.RapidAcrylicBackdrop {
                Theme = RootGrid.RequestedTheme, Tint = (float)_settings.AcrylicTintOpacity, Luminosity = (float)_settings.AcrylicLuminosityOpacity },
            "Mica" when Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported() => new Rapid.App.Services.RapidMicaBackdrop { Theme = RootGrid.RequestedTheme },
            "MicaAlt" when Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported() => new Rapid.App.Services.RapidMicaBackdrop { Theme = RootGrid.RequestedTheme, Alternate = true },
            _ => null };
        RowProgressFill.Appearance = _settings;
        var highContrast = Rapid.App.Services.AccessibilityState.IsHighContrast;
        _lastHighContrast = highContrast;
        Application.Current.Resources["RapidSelectionOpacity"] = highContrast ? 1d : Rapid.Core.SelectionHighlight.ClampOpacity(_settings.SelectionOpacity);
        Application.Current.Resources["RapidControlRadius"] = new CornerRadius(4);
        Application.Current.Resources["RapidRowCornerRadius"] = new CornerRadius(_settings.ControlRadius);
        var highlight = highContrast
            ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlHighlightAccentBrush"]
            : new SolidColorBrush(Rapid.App.Services.AppearanceColors.Parse(_settings.SelectionColor, Microsoft.UI.Colors.Yellow));
        Application.Current.Resources["RapidSelectionBrush"] = highlight;
        // Microsoft geometry: controls/backplates 4 DIP, transient surfaces 8 DIP.
        // Table customization must never flatten buttons, hover surfaces or dropdowns.
        foreach (var key in new[] { "ControlCornerRadius", "TextControlCornerRadius", "ButtonCornerRadius", "ToolTipCornerRadius", "ListViewItemCornerRadius" })
            Application.Current.Resources[key] = new CornerRadius(4);
        foreach (var key in new[] { "OverlayCornerRadius", "FlyoutPresenterCornerRadius", "MenuFlyoutPresenterCornerRadius", "ContentDialogCornerRadius", "TeachingTipCornerRadius" })
            Application.Current.Resources[key] = new CornerRadius(8);
        var rowMetrics = Rapid.Core.TableRowMetrics.ForDensity(_settings.RowDensity);
        Application.Current.Resources["RapidRowHeight"] = rowMetrics.Height;
        Application.Current.Resources["RapidRowPadding"] = new Thickness(16, rowMetrics.VerticalPadding, 16, rowMetrics.VerticalPadding);
        Application.Current.Resources["RapidProgressOpacity"] = Math.Clamp(_settings.ProgressTintOpacity, .08, .65);
        if (_uiReady) foreach (var item in _visible)
            if (DownloadList.ContainerFromItem(item) is ListViewItem container) ApplyRowContainerMetrics(container);
        if (_uiReady && TableHeader is not null) BuildColumns(TableHeader, true);
        if (_uiReady && DownloadList.ItemTemplate is { } rowTemplate) {
            DownloadList.ItemTemplate = null; DownloadList.ItemTemplate = rowTemplate;
        }
        Rapid.App.Services.WindowSurface.Apply(RootGrid, SystemBackdrop is not null, _foreground, _settings.BackdropMode.Contains("Acrylic"));
    }
    private static ElementTheme SystemTheme()
    {
        var background = new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Background);
        return background.R + background.G + background.B > 382 ? ElementTheme.Light : ElementTheme.Dark;
    }
    private async void OpenTorrent_Click(object sender, RoutedEventArgs e)
    {
        try {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add(".torrent");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            if (await picker.PickSingleFileAsync() is { } file) await ConfirmTorrentAsync(file.Path);
        } catch (Exception ex) { await ShowMessageAsync(ex.Message); }
    }
    private void Torrent_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Properties.ContainsKey(FileDragMarker)) { e.AcceptedOperation = DataPackageOperation.None; e.DragUIOverride.IsContentVisible = false; e.Handled = true; return; }
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Choose torrent files and destination";
        e.DragUIOverride.IsCaptionVisible = true;
        e.Handled = true;
    }
    private async void Torrent_Drop(object sender, DragEventArgs e)
    {
        if (e.DataView.Properties.ContainsKey(FileDragMarker)) {
            e.AcceptedOperation = DataPackageOperation.None; e.Handled = true; return;
        }
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.Handled = true;
        // Release Explorer's drag image/caption before opening ANY confirmation window.
        // Holding this deferral through a popup leaves the native drag visual on screen.
        e.DragUIOverride.IsCaptionVisible = false;
        e.DragUIOverride.IsContentVisible = false;
        e.DragUIOverride.IsGlyphVisible = false;
        var deferral = e.GetDeferral();
        string[] files = [];
        string? error = null;
        try {
            var items = await e.DataView.GetStorageItemsAsync();
            files = items.OfType<Windows.Storage.StorageFile>()
                .Where(f => f.FileType.Equals(".torrent", StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Path).ToArray();
            e.AcceptedOperation = files.Length > 0 ? DataPackageOperation.Copy : DataPackageOperation.None;
        }
        catch (Exception ex) { e.AcceptedOperation = DataPackageOperation.None; error = ex.Message; }
        finally { deferral.Complete(); }

        // Return from the drop handler before metadata loading or awaiting user input.
        DispatcherQueue.TryEnqueue(async () => {
            try {
                if (error is not null) { await ShowMessageAsync(error); return; }
                if (files.Length == 0) { await ShowMessageAsync("Drop a .torrent file to choose its files and destination."); return; }
                foreach (var file in files) await ConfirmTorrentAsync(file);
            }
            catch (Exception ex) { await ShowMessageAsync(ex.Message); }
        });
    }
    private async Task ConfirmTorrentAsync(string path)
    {
        var form = await TorrentAddForm.LoadAsync(path, _downloads.DefaultDirectory, _settings.TorrentDefaultOrder,
            WinRT.Interop.WindowNative.GetWindowHandle(this));
        var result = await ShowInWindowAsync(form, "Add torrent", 1040, 700);
        if (result is not (ContentDialogResult.Primary or ContentDialogResult.Secondary)) return;
        if (!form.CanPrimary) return;
        _downloads.Add(new Uri(path).AbsoluteUri, _downloads.OptionsFromSettings(result == ContentDialogResult.Primary) with {
            Directory = form.Destination, SortByType = false, TorrentFiles = form.SelectedPaths, TorrentOrder = form.Order
        });
        Refresh();
    }
    private async void AppearanceSettings_Click(object sender, RoutedEventArgs e) => await OpenSettingsAsync();
    private async void OpenPasteDialog()
    {
        if (_pasteDialogOpen) return;
        _pasteDialogOpen = true;
        try {
            var content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Text)) return;
            var text = (await content.GetTextAsync()).Trim();
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "ftp" or "magnet")) return;
            await AddFromClipboardAsync();
        } catch (Exception ex) { App.Log("Paste: " + ex.Message); }
        finally { _pasteDialogOpen = false; }
    }
}
