using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;

namespace Rapid.App.Dialogs;

/// <summary>Native WinUI sidebar inspector. Values come only from the live engine snapshot.</summary>
internal static class TorrentInspectorTabs
{
    public static NavigationView Build(DownloadItem item, UIElement general, DownloadService? downloads, FrameworkElement? lifetime = null)
    {
        var tabs = new NavigationView { PaneDisplayMode = NavigationViewPaneDisplayMode.Auto,
            CompactModeThresholdWidth = 480, ExpandedModeThresholdWidth = 780,
            OpenPaneLength = 148, CompactPaneLength = 40, IsPaneOpen = true, IsPaneToggleButtonVisible = true,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed, IsSettingsVisible = false,
            IsTitleBarAutoPaddingEnabled = false, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        tabs.Background = transparent;
        foreach (var key in new[] { "NavigationViewDefaultPaneBackground", "NavigationViewExpandedPaneBackground", "NavigationViewContentBackground", "NavigationViewTopPaneBackground", "NavigationViewContentGridBorderBrush" }) tabs.Resources[key] = transparent;
        var host = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        tabs.Content = host;
        string selected = "General";
        void Tab(string text, string glyph, object content) {
            tabs.MenuItems.Add(new NavigationViewItem { Content = text, Icon = new FontIcon { Glyph = glyph }, Tag = content });
        }
        tabs.SelectionChanged += (_, e) => {
            if (e.SelectedItem is NavigationViewItem page) { selected = page.Content?.ToString() ?? "General"; host.Content = page.Tag; }
        };
        Tab("General", "\uE946", general);
        Tab("History", "\uE81C", new TransferGraph(item));
        Tab("Network", "\uE968", TransferInspectorPanels.Network(item, downloads));
        if (!item.IsTorrent && !item.IsSiteVideo && !item.IsStream) Tab("Segments", "\uE9E9", TransferInspectorPanels.Segments(item));
        Tab("Integrity", "\uE73E", TransferInspectorPanels.Integrity(item));
        var eventLog = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 12 };
        var activity = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 13 };
        var facts = new Grid { ColumnSpacing = 18 };
        facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var pause = new Button { Content = "Pause", IsEnabled = false };
        var resume = new Button { Content = "Start / resume", IsEnabled = false };
        pause.Click += (_, _) => { if (downloads is not null) downloads.Pause(item); };
        resume.Click += (_, _) => { if (downloads is not null) downloads.Resume(item); };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { pause, resume } };
        var values = new Dictionary<string, TextBlock>();
        void UpdateFacts() {
            pause.IsEnabled = downloads is not null && item.CanPause;
            resume.IsEnabled = downloads is not null && item.CanResume;
            var current = InspectorFacts.Activity(item);
            foreach (var stale in values.Keys.Except(current.Select(f => f.Key)).ToArray()) values[stale].Text = "—";
            foreach (var fact in current) {
                if (!values.TryGetValue(fact.Key, out var value)) {
                    var index = facts.RowDefinitions.Count; facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var label = new TextBlock { Text = fact.Key, FontSize = 12, Foreground = FormKit.Res("TextFillColorSecondaryBrush"), Margin = new Thickness(0, 8, 0, 8), TextWrapping = TextWrapping.Wrap };
                    value = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, Margin = new Thickness(0, 8, 0, 8) };
                    Grid.SetRow(label, index); Grid.SetRow(value, index); Grid.SetColumn(value, 1);
                    facts.Children.Add(label); facts.Children.Add(value); values[fact.Key] = value;
                }
                if (value.Text != fact.Value) value.Text = fact.Value;
            }
        }
        var map = new Canvas { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var mapLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        var order = new ComboBox { Header = "Piece order", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Rarest first (recommended)", "Sequential", "Random" }, SelectedIndex = (int)item.TorrentOrder,
            IsEnabled = item.IsTorrent && downloads is not null };
        order.SelectionChanged += async (_, _) => {
            if (downloads is null || order.SelectedIndex < 0) return;
            try { await downloads.SetTorrentOrderAsync(item, (TorrentOrder)order.SelectedIndex); }
            catch (Exception ex) { mapLabel.Text = ex.Message; }
        };
        StackPanel Stack(params UIElement[] children) { var stack = new StackPanel { Padding = new Thickness(16), Spacing = 14 }; foreach (var child in children) stack.Children.Add(child); return stack; }
        ScrollViewer Scroll(UIElement content) => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        order.Visibility = item.IsTorrent ? Visibility.Visible : Visibility.Collapsed;
        Tab("Activity", "\uE9D9", Scroll(Stack(new TextBlock { Text = "Transfer activity", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, actions, facts, activity, order, new TextBlock { Text = "Session events", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, eventLog, new TextBlock { Text = "Bounded to the latest 128 events in this app session. Earlier runs and byte-by-byte activity are not reconstructed.", TextWrapping = TextWrapping.Wrap, FontSize = 12 })));
        var piecePanel = new Grid { Padding = new Thickness(12), RowSpacing = 10 };
        piecePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        piecePanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        piecePanel.Children.Add(mapLabel); Grid.SetRow(map, 1); piecePanel.Children.Add(map);
        if (item.IsTorrent) Tab("Pieces", "\uE80A", piecePanel);
        var peers = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 12 };
        var trackers = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 12 };
        var files = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 12 };
        if (item.IsTorrent) Tab("Peers", "\uE716", Scroll(Stack(peers)));
        if (item.IsTorrent) Tab("Trackers", "\uE774", Scroll(Stack(trackers)));
        if (item.IsTorrent) Tab("Files", "\uE8B7", Scroll(Stack(files)));
        tabs.SelectedItem = tabs.MenuItems[0];
        string? lastActivity = null;
        double[] lastBins = []; double lastWidth = -1, lastHeight = -1;
        void Update() {
            if (!tabs.IsLoaded || tabs.XamlRoot?.IsHostVisible != true) return;
            if (selected is "General" or "History" or "Network" or "Integrity" or "Segments") return;
            if (selected == "Activity") {
                UpdateFacts();
                var events = item.ActivityEvents;
                var log = events.Length == 0 ? "No events recorded in this app session." : string.Join("\n", events.Reverse().Select(entry => $"{entry.Time.LocalDateTime:HH:mm:ss}  {entry.Message}"));
                if (eventLog.Text != log) eventLog.Text = log;
            }
            var t = item.Torrent;
            var activityText = item.IsTorrent
                ? $"State: {(item.IsComplete ? "Complete" : t?.State ?? item.StatusLabel)}\nSize: {item.SizeText}\nVerified: {item.PercentText}\nDownload: {DownloadItem.FormatBytes((long)item.BytesPerSecond)}/s\n"
                    + $"Connected seeders: {t?.Seeders ?? 0}\nConnected leechers: {t?.Leechers ?? 0}\nKnown available peers: {t?.AvailablePeers ?? 0}\n"
                    + $"Payload received: {DownloadItem.FormatBytes(t?.Downloaded ?? 0)}\nUploaded: {DownloadItem.FormatBytes(t?.Uploaded ?? 0)}\nProtocol received: {DownloadItem.FormatBytes(t?.ProtocolReceived ?? 0)}\nProtocol sent: {DownloadItem.FormatBytes(t?.ProtocolSent ?? 0)}\nOutstanding block requests: {t?.OutstandingBlocks ?? 0}\nHash failures: {t?.HashFailures ?? 0}\n\nCounters cover this session. Packet counts are not exposed by the engine. Uploading stops when the download completes."
                : "";
            if (selected == "Activity" && lastActivity != activityText) { activity.Text = activityText; lastActivity = activityText; }
            if (!item.IsTorrent) return;
            if (selected == "Peers") peers.Text = t?.Peers.Length > 0 ? string.Join("\n\n", t.Peers.Select(p => $"{p.Address}\n{p.Client} · {(p.Seeder ? "Seeder" : "Leecher")} · ↓ {DownloadItem.FormatBytes(p.DownloadRate)}/s · ↑ {DownloadItem.FormatBytes(p.UploadRate)}/s")) : "No connected torrent peers.";
            if (selected == "Trackers") trackers.Text = t?.Trackers.Length > 0 ? string.Join("\n\n", t.Trackers) : "No tracker metadata. Public torrents can also discover peers through DHT.";
            if (selected == "Files") files.Text = t?.Files.Length > 0 ? string.Join("\n", t.Files) : item.Name;
            if (selected != "Pieces") return;
            var bits = t?.VerifiedPieces ?? [];
            mapLabel.Text = bits.Length == 0 ? "No verified-piece map yet. Waiting for torrent metadata." : $"{bits.Count(p => p):N0} / {bits.Length:N0} verified pieces · {DownloadItem.FormatBytes(t!.PieceLength)} per piece";

            var bins = PieceMapBins.Aggregate(bits, 800);
            var width = Math.Max(1, map.ActualWidth); var height = Math.Max(1, map.ActualHeight);
            if (lastBins.SequenceEqual(bins) && width == lastWidth && height == lastHeight) return;
            lastBins = bins; lastWidth = width; lastHeight = height;
            while (map.Children.Count > bins.Length) map.Children.RemoveAt(map.Children.Count - 1);
            var columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(bins.Length * width / height)));
            var rows = Math.Max(1, (int)Math.Ceiling(bins.Length / (double)columns));
            var cellWidth = width / columns; var cellHeight = height / rows;
            for (var i = 0; i < bins.Length; i++) {
                var block = i < map.Children.Count ? (Border)map.Children[i] : new Border { CornerRadius = new CornerRadius(2), Background = FormKit.Res("RapidAccentBrush") };
                block.Width = Math.Max(1, cellWidth - 3); block.Height = Math.Max(1, cellHeight - 3); block.Opacity = .10 + .90 * bins[i];
                ToolTipService.SetToolTip(block, $"Group {i + 1}: {bins[i]:P0} verified");
                Canvas.SetLeft(block, (i % columns) * cellWidth); Canvas.SetTop(block, (i / columns) * cellHeight); if (i >= map.Children.Count) map.Children.Add(block);
            }
        }
        map.SizeChanged += (_, _) => Update();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tabs.SelectionChanged += (_, _) => Update();
        var dirty = true;
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => dirty = true;
        timer.Tick += (_, _) => { if (dirty && tabs.XamlRoot?.IsHostVisible == true) { dirty = false; Update(); } };
        tabs.Loaded += (_, _) => { item.PropertyChanged += Changed; Update(); timer.Start(); };
        tabs.Unloaded += (_, _) => { item.PropertyChanged -= Changed; timer.Stop(); };
        Update(); return tabs;
    }
}
