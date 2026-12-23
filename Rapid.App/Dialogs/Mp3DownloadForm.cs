using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Rapid.App.Dialogs;

/// <summary>One real audio-extraction task; no silent conversion of every video.</summary>
internal sealed class Mp3DownloadForm : UserControl, IButtonStateWindowForm
{
    private readonly TextBox _url = new() { Header = "YouTube or supported video-page URL", PlaceholderText = "https://www.youtube.com/watch?v=…" };
    public string Address => _url.Text.Trim();
    public string PrimaryText => "Download MP3";
    public string? SecondaryText => "Add for later";
    public string? CancelText => "Cancel";
    public bool AccentPrimary => true;
    public bool CanPrimary => Uri.TryCreate(Address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
    public bool CanSecondary => CanPrimary;
    public event EventHandler? ButtonStateChanged;
    public Mp3DownloadForm()
    {
        _url.TextChanged += (_, _) => ButtonStateChanged?.Invoke(this, EventArgs.Empty);
        Content = new StackPanel { Spacing = 14, Children = {
            new TextBlock { Text = "Download MP3 audio", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
            _url,
            new TextBlock { Text = "Downloads the best available audio, then converts it to MP3 with ffmpeg. Uses the audio quality and explicit cookie-file preferences in Settings. One video per task; no playlist is fetched silently. Only download content you are authorized to save.", TextWrapping = TextWrapping.Wrap }
        } };
    }
}
