using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Hosting;
using System.Numerics;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private bool _searchExpanded;
    private void Toolbar_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutSearch();
    private void LayoutSearch()
    {
        if (SearchBox is null || SearchToggle is null) return;
        var compact = CommandBand.ActualWidth < 1040;
        SearchBox.Visibility = !compact || _searchExpanded ? Visibility.Visible : Visibility.Collapsed;
        SearchToggle.Visibility = compact && !_searchExpanded ? Visibility.Visible : Visibility.Collapsed;
        FilterTools.Visibility = Commands.Visibility = AddTools.Visibility = _searchExpanded ? Visibility.Collapsed : Visibility.Visible;
        SearchClose.Visibility = _searchExpanded ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(SearchBox, _searchExpanded ? 0 : 1); Grid.SetColumnSpan(SearchBox, _searchExpanded ? 3 : 1);
    }
    private void OpenSearch()
    {
        if (CommandBand.ActualWidth < 1040) _searchExpanded = true;
        LayoutSearch(); SearchBox.Focus(FocusState.Keyboard);
        if (new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) {
            var visual = ElementCompositionPreview.GetElementVisual(SearchBox);
            var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
            animation.InsertKeyFrame(0, new Vector3(.2f, 1, 1)); animation.InsertKeyFrame(1, Vector3.One);
            animation.Duration = TimeSpan.FromMilliseconds(180); visual.StartAnimation("Scale", animation);
        }
    }
    private void SearchToggle_Click(object sender, RoutedEventArgs e) => OpenSearch();
    private void SearchClose_Click(object sender, RoutedEventArgs e) { _searchExpanded = false; SearchBox.Text = ""; LayoutSearch(); }
    private void Search_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_searchExpanded && e.Key == Windows.System.VirtualKey.Escape) { e.Handled = true; SearchClose_Click(sender, new RoutedEventArgs()); }
    }
    private readonly HashSet<Grid> _stripeRows = [];
    private void TransferRow_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs e) => PaintTransferRow((Grid)sender);
    private void TransferRow_ActualThemeChanged(FrameworkElement sender, object args) => PaintTransferRow((Grid)sender);
    private void TransferRow_Unloaded(object sender, RoutedEventArgs e) => _stripeRows.Remove((Grid)sender);
    private void TransferRow_Loaded(object sender, RoutedEventArgs e)
    {
        var row = (Grid)sender; _stripeRows.Add(row); PaintTransferRow(row);
    }
    private readonly Dictionary<Rapid.Core.DownloadItem, int> _visibleRowIndices = new(ReferenceEqualityComparer.Instance);
    private void RefreshRowStripes()
    {
        _visibleRowIndices.Clear();
        for (var i = 0; i < _visible.Count; i++) _visibleRowIndices[_visible[i]] = i;
        foreach (var row in _stripeRows.ToArray()) PaintTransferRow(row);
    }
    private void PaintTransferRow(Grid row)
    {
        if (row.DataContext is not Rapid.Core.DownloadItem item) return;
        var index = _visibleRowIndices.TryGetValue(item, out var position) ? position : -1;
        var highContrast = Rapid.App.Services.AccessibilityState.IsHighContrast;
        // A repeating translucent overlay, not opaque cards: the window's native
        // material remains visible through both rows. Never accumulate by row index.
        var alpha = Rapid.Core.TableStripes.OverlayAlpha(index, _settings.StripeOpacity);
        var shade = row.ActualTheme == ElementTheme.Light ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White;
        shade.A = highContrast ? (byte)0 : alpha;
        row.Background = new SolidColorBrush(shade);
        if (!highContrast) {
            var solid = Rapid.App.Services.AppearanceColors.Parse(_settings.AccentColor, new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent));
            foreach (var fill in row.Children.OfType<RowProgressFill>()) fill.Foreground = new SolidColorBrush(solid);
        }
    }
    private void PasteMagnet_Click(object sender, RoutedEventArgs e) => NewDownload_Click(sender, e);
}
