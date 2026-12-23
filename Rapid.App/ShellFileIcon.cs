using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media;
using Rapid.App.Services;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Rapid.App;

/// <summary>Recycling-safe Explorer association icon. Decorative; the adjacent filename is the accessible label.</summary>
public sealed class ShellFileIcon : UserControl
{
    private readonly Image _image = new() { Width = 32, Height = 32, Stretch = Stretch.Uniform };
    private readonly FontIcon _fallback = new() { Glyph = "\uE8A5", FontSize = 24 };
    private int _version;
    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(
        nameof(FileName), typeof(string), typeof(ShellFileIcon), new PropertyMetadata("", Changed));
    public string FileName { get => (string)GetValue(FileNameProperty); set => SetValue(FileNameProperty, value); }
    public ShellFileIcon()
    {
        Width = Height = 28; MinWidth = MinHeight = 0;
        Padding = new Thickness(0); BorderThickness = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
        HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
        IsTabStop = false;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(this, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var grid = new Grid { Width = 32, Height = 32 };
        grid.Children.Add(_fallback); grid.Children.Add(_image);
        // Keep the native bitmap canvas intact; uniformly fit the entire 32px image
        // to the actual row slot instead of clipping a fixed-size image in small rows.
        Content = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Child = grid };
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => { ++_version; _image.Source = null; };
    }
    private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((ShellFileIcon)sender).Refresh();
    private async void Refresh()
    {
        var version = ++_version;
        _image.Source = null; _fallback.Visibility = Visibility.Visible;
        try {
            var pixels = await ShellFileIcons.GetAsync(FileName ?? "");
            if (pixels is null) pixels = await ShellFileIcons.GetAsync("");
            if (version != _version || pixels is null) return;
            var bitmap = new WriteableBitmap(32, 32);
            using (var stream = bitmap.PixelBuffer.AsStream()) { await stream.WriteAsync(pixels); }
            if (version != _version) return;
            bitmap.Invalidate();
            _image.Source = bitmap; _fallback.Visibility = Visibility.Collapsed;
        } catch (Exception ex) { App.Log("Shell icon display failed: " + ex.Message); }
    }
}
