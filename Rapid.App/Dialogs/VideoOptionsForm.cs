using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using Rapid.App.Services;

namespace Rapid.App.Dialogs;

/// <summary>Selects actual source formats; does not promise unavailable transcoding or byte sizes.</summary>
public sealed class VideoOptionsForm : UserControl, IButtonStateWindowForm
{
    private readonly ComboBox _quality = new() { Header = "Quality", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _container = new() { Header = "Source container", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _codec = new() { Header = "Codec", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _format = new() { Header = "Format", HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = "Label" };
    private readonly IReadOnlyList<MediaFormat> _formats;
    private readonly TextBlock _info = new() { TextWrapping = TextWrapping.Wrap };
    public string PrimaryText => "Download";
    public string? SecondaryText => "Add for later";
    public string? CancelText => "Cancel";
    public bool AccentPrimary => true;
    public bool CanPrimary => Selected is not null;
    public bool CanSecondary => CanPrimary;
    public event EventHandler? ButtonStateChanged;
    public MediaFormat? Selected => _format.SelectedItem as MediaFormat;
    public VideoOptionsForm(IReadOnlyList<MediaFormat> formats, string title, AppSettings? settings = null)
    {
        _formats = formats;
        _quality.ItemsSource = new[] { "All" }.Concat(formats.Select(Quality).Distinct()).ToArray();
        _container.ItemsSource = new[] { "All" }.Concat(formats.Select(f => f.Extension ?? "Unknown").Distinct()).ToArray();
        _codec.ItemsSource = new[] { "All" }.Concat(formats.Select(Codec).Distinct()).ToArray();
        _quality.SelectedIndex = _container.SelectedIndex = _codec.SelectedIndex = 0;
        _quality.SelectionChanged += (_, _) => Filter(); _container.SelectionChanged += (_, _) => Filter(); _codec.SelectionChanged += (_, _) => Filter();
        _format.SelectionChanged += (_, _) => {
            var f = Selected;
            _info.Text = f is null ? "No matching formats." : (f.Size is > 0 ? $"{(f.ApproximateSize ? "Estimated " : "")}{DownloadItem.FormatBytes(f.Size.Value)}" : "Size is not reported by this source.")
                + (f.VideoOnly ? " · Video and best compatible audio will be merged. ffmpeg is required. Final size includes audio." : "");
            ButtonStateChanged?.Invoke(this, EventArgs.Empty);
        };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = {
            new FontIcon { Glyph = "\uE714", FontSize = 24 }, new TextBlock { Text = title, FontSize = 20, MaxWidth = 460, TextWrapping = TextWrapping.Wrap }
        }};
        Content = new StackPanel { Spacing = 10, Children = { header, _quality, _container, _codec, _format, _info } };
        Filter();
        if (MediaPreferences.Preferred(formats, settings ?? AppSettings.Load()) is { } preferred) _format.SelectedItem = preferred;
    }
    private static string Quality(MediaFormat f) => f.AudioOnly ? "Audio only" : f.Height is { } height ? $"{height}p" : "Unknown";
    private static string Codec(MediaFormat f) => (f.AudioOnly ? f.AudioCodec : f.VideoCodec) ?? "Unknown";
    private void Filter()
    {
        var filtered = _formats.Where(f => (_quality.SelectedItem as string == "All" || Quality(f) == _quality.SelectedItem as string)
            && (_container.SelectedItem as string == "All" || (f.Extension ?? "Unknown") == _container.SelectedItem as string)
            && (_codec.SelectedItem as string == "All" || Codec(f) == _codec.SelectedItem as string)).ToArray();
        _format.ItemsSource = filtered; _format.SelectedIndex = filtered.Length > 0 ? 0 : -1;
    }
}
