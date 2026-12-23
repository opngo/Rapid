using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rapid.App.Services;
using Rapid.Core;

namespace Rapid.App.Dialogs;
public sealed partial class SettingsDialog
{
    /// <summary>All settings colors share the native WinUI picker; hex entry remains available.
    /// The picker edits the textbox draft only. Neither picker acceptance nor dismissal saves Settings.</summary>
    private static FrameworkElement ColorEditor(TextBox input, string label, bool allowSystem = false)
    {
        input.Width = 120;
        input.MaxLength = allowSystem ? 16 : 7;
        AutomationProperties.SetName(input, label + " hex value" + (allowSystem ? " or System" : ""));
        var swatch = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1), BorderBrush = FormKit.Res("ControlStrokeColorDefaultBrush") };
        var choose = new Button { Content = swatch, Width = 36, Height = 32, Padding = new Thickness(7), CornerRadius = new CornerRadius(4) };
        AutomationProperties.SetName(choose, "Choose " + label.ToLowerInvariant() + " color");
        ToolTipService.SetToolTip(choose, "Open Windows color picker for " + label.ToLowerInvariant());
        Windows.UI.Color Fallback() => label == "Row text color"
            ? ((SolidColorBrush)Application.Current.Resources["TextFillColorPrimaryBrush"]).Color
            : new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
        void UpdateSwatch() {
            swatch.Background = new SolidColorBrush(AppearanceColors.Parse(input.Text.Trim(), Fallback()));
        }
        input.TextChanged += (_, _) => UpdateSwatch(); UpdateSwatch();
        choose.Click += (_, _) => {
            // Construct lazily so unopened Settings rows do not allocate color spectra.
            var picker = new ColorPicker {
                Color = AppearanceColors.Parse(input.Text.Trim(), Fallback()), Width = 280,
                IsAlphaEnabled = false, IsAlphaSliderVisible = false, IsAlphaTextInputVisible = false,
                IsHexInputVisible = true, IsColorChannelTextInputVisible = true,
                IsColorPreviewVisible = true, IsMoreButtonVisible = false,
            };
            AutomationProperties.SetName(picker, label + " color picker");
            var panel = new StackPanel { Spacing = 10, MaxWidth = 296 };
            panel.Children.Add(new TextBlock { Text = label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(picker);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var flyout = new Flyout { Content = new ScrollViewer { Content = panel, MaxHeight = 500,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            var use = new Button { Content = "Use color", CornerRadius = new CornerRadius(4) };
            use.Click += (_, _) => { var color = picker.Color; input.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}"; flyout.Hide(); };
            actions.Children.Add(use);
            if (allowSystem) {
                var system = new Button { Content = "System", CornerRadius = new CornerRadius(4) };
                system.Click += (_, _) => { input.Text = "System"; flyout.Hide(); };
                actions.Children.Add(system);
            }
            var cancel = new Button { Content = "Cancel", CornerRadius = new CornerRadius(4) };
            cancel.Click += (_, _) => flyout.Hide(); actions.Children.Add(cancel);
            panel.Children.Add(actions);
            flyout.ShowAt(choose);
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { input, choose } };
    }
}
