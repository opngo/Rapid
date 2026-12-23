using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;
using Rapid.App.Services;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private void DownloadList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer is ListViewItem container) ApplyRowContainerMetrics(container);
    }
    private void ApplyRowContainerMetrics(ListViewItem container)
    {
        var metrics = TableRowMetrics.ForDensity(_settings.RowDensity);
        container.CornerRadius = new CornerRadius(_settings.ControlRadius);
        container.MinHeight = 0; container.MaxHeight = metrics.Height; container.Height = metrics.Height;
        container.Padding = new Thickness(0); container.Margin = new Thickness(0);
        container.VerticalContentAlignment = VerticalAlignment.Stretch;
    }
    private void TableRow_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args) => BuildColumns((Grid)sender, false);
    private void TableHeader_Loaded(object sender, RoutedEventArgs e) => BuildColumns((Grid)sender, true);
    private void TableRow_Loaded(object sender, RoutedEventArgs e) => BuildColumns((Grid)sender, false);
    private void BuildColumns(Grid grid, bool header)
    {
        grid.Children.Clear(); grid.ColumnDefinitions.Clear();
        var columns = TableAppearance.Normalize(_settings.Columns).Where(c => c.Visible).ToArray();
        var highContrast = Rapid.App.Services.AccessibilityState.IsHighContrast;
        for (var i = 0; i < columns.Length; i++) {
            var c = columns[i];
            grid.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = c.Key == "Name" ? c.Width : 0, Width = c.Key == "Name" ? new GridLength(1, GridUnitType.Star) : new GridLength(c.Width) });
            var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = Math.Clamp(_settings.RowFontSize, 11, 18) };
            if (!highContrast) {
                var fallback = ((SolidColorBrush)Application.Current.Resources["TextFillColorPrimaryBrush"]).Color;
                text.Foreground = new SolidColorBrush(AppearanceColors.Parse(_settings.RowTextColor, fallback));
            }
            if (header) { text.Text = c.Key; text.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold; }
            else if (grid.DataContext is DownloadItem item) {
                var path = c.Key switch { "Name" => "Name", "Size" => "SizeText", "Speed" => "SpeedText", "Date" => "DateText",
                    "Status" => "StatusLabel", "ETA" => "BytesPerSecond", "Type" => "Category", "Source" => "Url", _ => "Torrent" };
                text.SetBinding(TextBlock.TextProperty, new Binding { Path = new PropertyPath(path), Mode = BindingMode.OneWay,
                    Converter = new ColumnConverter(c.Key, item, _settings.DateDisplayFormat) });
                if (c.Key == "Speed") text.SetBinding(TextBlock.ForegroundProperty, new Binding {
                    Path = new PropertyPath("Status"), Mode = BindingMode.OneWay,
                    Converter = new SpeedForegroundConverter(text, text.Foreground) });
                if (c.Key == "Name") text.SetBinding(ToolTipService.ToolTipProperty, new Binding { Path = new PropertyPath("Name") });
            }
            FrameworkElement content = text;
            if (!header && c.Key == "Name" && _settings.ShowFileIcons) {
                var iconSize = TableRowMetrics.ForDensity(_settings.RowDensity).IconSize;
                var icon = new ShellFileIcon { Width = iconSize, Height = iconSize, VerticalAlignment = VerticalAlignment.Center }; icon.SetBinding(ShellFileIcon.FileNameProperty, new Binding { Path = new PropertyPath("Name") });
                var name = new Grid { ColumnSpacing = 8 }; name.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                name.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                name.Children.Add(icon); Grid.SetColumn(text, 1); name.Children.Add(text); content = name;
            }
            if (header && c.Key is "Name" or "Size" or "Date" or "Type") {
                var current = DownloadOrdering.Normalize(_settings.LibrarySort);
                var ascending = c.Key switch { "Name" => current == "Name", "Size" => current == "Smallest", "Date" => current == "Oldest", _ => current == "Type" };
                var active = c.Key switch { "Name" => current is "Name" or "NameDescending", "Size" => current is "Size" or "Smallest", "Date" => current is "Newest" or "Oldest", _ => current is "Type" or "TypeDescending" };
                text.Text = c.Key + (active ? ascending ? " ↑" : " ↓" : "");
                var button = new Button { Content = text, CornerRadius = new CornerRadius(6), MinHeight = 28, Margin = new Thickness(-4, -2, -4, -2), Padding = new Thickness(4), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                var column = c.Key;
                button.Click += (_, _) => SetTableSort(DownloadOrdering.ToggleColumn(column, _settings.LibrarySort));
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, "Sort by " + c.Key + (active ? ascending ? ", ascending" : ", descending" : ""));
                ToolTipService.SetToolTip(button, "Sort by " + c.Key + "; click again to reverse");
                content = button;
            }
            if (header && content is TextBlock) {
                // Read-only column labels get the same rounded hover, without pretending to sort.
                var label = new Border { Child = text, CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(4), Margin = new Thickness(-4, -2, -4, -2), MinHeight = 28,
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
                label.PointerEntered += (_, _) => label.Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"];
                label.PointerExited += (_, _) => label.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                content = label;
            }
            Grid.SetColumn(content, i); grid.Children.Add(content);
        }
    }
    private sealed class SpeedForegroundConverter(TextBlock target, Brush normal) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (Rapid.App.Services.AccessibilityState.IsHighContrast)
                return new SolidColorBrush(new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Foreground));
            if (value is not DownloadStatus.Complete) return normal;
            // Pale green on dark material; stronger green for readable light-theme text.
            return new SolidColorBrush(target.ActualTheme == ElementTheme.Light
                ? Microsoft.UI.ColorHelper.FromArgb(255, 36, 106, 56)
                : Microsoft.UI.ColorHelper.FromArgb(255, 166, 216, 174));
        }
        public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
    }
    private sealed class ColumnConverter(string key, DownloadItem item, string dateFormat) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language) => key switch {
            "Date" => item.Added.LocalDateTime.ToString(dateFormat is "d" or "yyyy-MM-dd" ? dateFormat : "g"),
            "ETA" => item.TimeLeft is { } left ? left.ToString(@"hh\:mm\:ss") : "—",
            "Source" => Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) ? uri.Host : "—",
            "Uploaded" => item.IsTorrent ? DownloadItem.FormatBytes(item.Torrent?.Uploaded ?? 0) : "—",
            "Upload speed" => item.IsTorrent ? DownloadItem.FormatBytes(item.Torrent?.Peers.Sum(p => p.UploadRate) ?? 0) + "/s" : "—",
            _ => value?.ToString() ?? "—" };
        public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
    }
}
