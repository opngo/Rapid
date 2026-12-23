using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.App.Services;

namespace Rapid.App.Dialogs;

/// <summary>Compact native confirmation with an icon, heading and explicit consequences.</summary>
public sealed class MessageWindowForm : UserControl, IWindowFormChrome
{
    public string PrimaryText { get; }
    public string? SecondaryText { get; }
    public string? CancelText { get; }
    public bool AccentPrimary { get; }
    public bool CanPrimary => true;
    public bool CanSecondary => true;
    public Thickness BodyPadding => new(12);
    public UIElement? FooterStart => null;
    public MessageWindowForm(string message, string primaryText = "OK", string? cancelText = null,
        string? secondaryText = null, FrameworkElement? extraContent = null,
        bool accentPrimary = true, double width = 440, string? heading = null, bool destructive = false)
    {
        PrimaryText = primaryText; CancelText = cancelText; SecondaryText = secondaryText; AccentPrimary = accentPrimary;
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        header.Children.Add(new FontIcon { Glyph = destructive ? "\uE7BA" : "\uE946", FontSize = 22, Foreground = FormKit.Res(destructive ? "SystemFillColorCriticalBrush" : "RapidAccentBrush") });
        header.Children.Add(new TextBlock { Text = heading ?? (cancelText is null ? "Rapid" : "Confirm action"), FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        var content = new StackPanel { Spacing = 10, MaxWidth = width };
        content.Children.Add(header);
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
        if (extraContent is not null) content.Children.Add(extraContent);
        Content = content.Compact();
    }
}
