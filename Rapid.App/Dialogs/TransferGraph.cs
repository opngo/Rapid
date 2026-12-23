using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Rapid.Core;
using Windows.Foundation;

namespace Rapid.App.Dialogs;

/// <summary>A plain native chart with per-download, bounded inspector-session measurements.</summary>
internal sealed class TransferGraph : Grid
{
    private readonly ComboBox _metric = new() { ItemsSource = new[] { "Progress", "Download speed", "Upload speed", "Logical file writes", "Physical disk reads", "Physical disk writes", "Transfer overview" }, SelectedIndex = 6, MinWidth = 180 };
    private readonly ComboBox _period = new() { ItemsSource = new[] { "Last minute", "Last 5 minutes", "Last 15 minutes", "Session (up to 1 hour)" }, SelectedIndex = 1, MinWidth = 160 };
    private readonly Canvas _plot = new() { MinHeight = 160, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly TextBlock _legend = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBlock _scale = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _hover = new() { Text = "Move over the graph for a timestamp and value.", TextWrapping = TextWrapping.Wrap };
    private readonly TransferHistory _history = new();
    private readonly AppSettings _appearance = AppSettings.Load();
    private TransferSample[] _shown = [];
    private readonly DateTimeOffset _opened = DateTimeOffset.UtcNow;
    private DateTimeOffset _from;
    private double _duration;
    private readonly ToolTip _tooltip = new();

    public TransferGraph(DownloadItem item)
    {
        Padding = new Thickness(12); RowSpacing = 10;
        if (item.IsComplete) _metric.SelectedIndex = 0;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var export = new Button { Content = new FontIcon { Glyph = "\uE8C8", FontSize = 16 } };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(export, "Copy visible history as CSV");
        ToolTipService.SetToolTip(export, "Copy visible history as CSV");
        export.Click += (_, _) => {
            var csv = new System.Text.StringBuilder("Time,ProgressPercent,DownloadBytesPerSecond,UploadBytesPerSecond,LogicalWrittenBytesPerSecond\r\n");
            string Number(double? value) => value?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "";
            foreach (var sample in _shown) csv.AppendLine($"{sample.Time:O},{Number(sample.Progress)},{Number(sample.DownloadRate)},{Number(sample.UploadRate)},{Number(sample.LogicalWriteRate)}");
            var data = new Windows.ApplicationModel.DataTransfer.DataPackage(); data.SetText(csv.ToString());
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data); _hover.Text = "Visible samples copied as CSV. Blank values mean unavailable.";
        };
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _metric, _period, export } });
        var labels = new StackPanel { Spacing = 6, Children = { _scale, _legend } }; Grid.SetRow(labels, 1); Children.Add(labels); Grid.SetRow(_plot, 2); Children.Add(_plot);
        Grid.SetRow(_hover, 3); Children.Add(_hover);
        var note = new TextBlock { Text = "Task Manager-style overview overlays download, available torrent upload and logical-write rates on one shared bytes/s scale. Lines are visually interpolated, not additional measurements. Samples are measured only while History is visible; retained in this window for up to one hour. Earlier transfer speeds are not recorded. Logical writes are committed-byte deltas, not physical disk throughput. Disk reads/writes are not instrumented; logical writes are unavailable for torrent/video engines. Torrent upload is payload-counter change; other downloads have no upload metric.", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        var explanation = new Expander { Header = "About these measurements", Content = note, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        Grid.SetRow(explanation, 4); Children.Add(explanation);
        var facts = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 13 };
        void UpdateFacts() => facts.Text = $"{item.Name}\n{item.StatusLabel} · {item.SizeText} · Received {DownloadItem.FormatBytes(item.BytesCompleted)}"
            + (item.CompletedAt is { } completed ? $"\nCompleted {completed.LocalDateTime:f}" : "")
            + (item.IsComplete ? "\nThis file has finished. No pre-completion speed history was stored; switch to Progress to see its current completion level." : "\nLive measurements start when you view this page. Gaps mean no samples were taken.");
        Grid.SetRow(facts, 5); Children.Add(facts); UpdateFacts();
        ToolTipService.SetToolTip(_plot, _tooltip);
        _plot.PointerMoved += (_, e) => {
            if (_shown.Length == 0 || _plot.ActualWidth <= 0) return;
            var ratio = Math.Clamp((e.GetCurrentPoint(_plot).Position.X - 9) / Math.Max(1, _plot.ActualWidth - 18), 0, 1);
            var time = _from.AddSeconds(ratio * _duration);
            var sample = _shown.MinBy(s => Math.Abs((s.Time - time).TotalSeconds))!;
            _hover.Text = Describe(sample);
            _tooltip.Content = _hover.Text;
        };
        // Coalesce resize storms instead of rebuilding the graph on every native size message.
        var resize = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        resize.Tick += (_, _) => { resize.Stop(); Draw(); };
        _metric.SelectionChanged += (_, _) => Draw(); _period.SelectionChanged += (_, _) => Draw();
        _plot.SizeChanged += (_, _) => { resize.Stop(); resize.Start(); };
        _plot.Loaded += (_, _) => Draw();
        Unloaded += (_, _) => resize.Stop();
        long? lastUploaded = null; DateTimeOffset? lastSample = null;
        void Sample() {
            UpdateFacts();
            var now = DateTimeOffset.UtcNow; var uploaded = item.Torrent?.Uploaded;
            double? uploadRate = uploaded is { } current && lastUploaded is { } previous && current >= previous && lastSample is { } last
                ? (current - previous) / Math.Max(.001, (now - last).TotalSeconds) : null;
            _history.Add(now, item.IsComplete ? 100 : item.TotalBytes is > 0 || item.ProgressOverride is not null ? item.Progress : null,
                item.IsActive ? item.BytesPerSecond : 0, item.IsTorrent ? uploadRate : null,
                item.IsSiteVideo || item.IsStream || item.IsTorrent ? null : item.BytesCompleted);
            lastUploaded = uploaded; lastSample = now; Draw();
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => { if (XamlRoot?.IsHostVisible == true) { Sample(); } };
        Loaded += (_, _) => { Sample(); timer.Start(); };
        Unloaded += (_, _) => { timer.Stop(); };
    }
    private double? Value(TransferSample s) => _metric.SelectedIndex switch { 0 => s.Progress, 1 => s.DownloadRate, 2 => s.UploadRate, 3 => s.LogicalWriteRate, _ => null };
    private string ValueText(double? value) => value is not { } n ? "Not available" : _metric.SelectedIndex == 0 ? $"{n:0.0}%" : DownloadItem.FormatBytes((long)n) + "/s";
    private static string Rate(double? value) => value is { } n ? DownloadItem.FormatBytes((long)Math.Max(0, n)) + "/s" : "Unavailable";
    private string Describe(TransferSample sample) => _metric.SelectedIndex == 6
        ? $"{sample.Time.LocalDateTime:HH:mm:ss} · ↓ {Rate(sample.DownloadRate)} · ↑ {Rate(sample.UploadRate)} · Logical write {Rate(sample.LogicalWriteRate)} · Physical read/write unavailable"
        : $"{sample.Time.LocalDateTime:HH:mm:ss} · {ValueText(Value(sample))}";
    private void Draw()
    {
        if (!_plot.IsLoaded || XamlRoot?.IsHostVisible != true) return;
        _plot.Children.Clear();
        var now = DateTimeOffset.UtcNow;
        var seconds = _period.SelectedIndex switch { 0 => 60d, 1 => 300d, 2 => 900d, _ => 3600d };
        // Use only the observed session, not five blank minutes before the first measurement.
        _from = now.AddSeconds(-seconds) > _opened ? now.AddSeconds(-seconds) : _opened;
        _duration = Math.Max(1, (now - _from).TotalSeconds); _shown = _history.Since(_from);
        var series = new List<(string Label, string Color, Func<TransferSample, double?> Read)>();
        if (_metric.SelectedIndex == 6) {
            series.Add(("Download", _appearance.GraphDownloadColor, s => s.DownloadRate));
            series.Add(("Upload", _appearance.GraphUploadColor, s => s.UploadRate));
            series.Add(("Logical write", _appearance.GraphWriteColor, s => s.LogicalWriteRate));
        } else series.Add((_metric.SelectedItem?.ToString() ?? "Progress", _metric.SelectedIndex switch { 2 => _appearance.GraphUploadColor, 3 => _appearance.GraphWriteColor, _ => _appearance.GraphDownloadColor }, Value));
        _legend.Inlines.Clear();
        foreach (var line in series) {
            var color = Rapid.App.Services.AppearanceColors.Parse(line.Color, Microsoft.UI.Colors.DeepSkyBlue);
            var latest = _shown.Length > 0 ? line.Read(_shown[^1]) : null;
            _legend.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = "● " + line.Label + ": " + (_metric.SelectedIndex == 0 ? ValueText(latest) : Rate(latest)) + "   ", Foreground = new SolidColorBrush(color) });
        }
        var valid = series.SelectMany(line => _shown.Select(line.Read)).Where(v => v.HasValue).Select(v => v!.Value).ToArray();
        var width = _plot.ActualWidth; var height = _plot.ActualHeight;
        if (width < 30 || height < 30) return;
        const double inset = 9;
        var w = width - inset * 2; var h = height - inset * 2;
        var max = _metric.SelectedIndex == 0 ? 100 : Math.Max(1024, valid.Length == 0 ? 1024 : valid.Max() * 1.15);
        for (var i = 0; i <= 4; i++) _plot.Children.Add(new Line { X1 = inset, X2 = width - inset, Y1 = inset + h * i / 4, Y2 = inset + h * i / 4,
            Stroke = FormKit.Res("TextFillColorSecondaryBrush"), Opacity = .2, StrokeThickness = 1 });
        for (var i = 0; i <= 10; i++) _plot.Children.Add(new Line { X1 = inset + w * i / 10, X2 = inset + w * i / 10, Y1 = inset, Y2 = height - inset,
            Stroke = FormKit.Res("TextFillColorSecondaryBrush"), Opacity = .1, StrokeThickness = 1 });
        if (valid.Length == 0) { _scale.Text = "Unavailable: this engine/session does not report this measurement. No substitute values are plotted."; _hover.Text = "Physical disk read/write monitoring is not implemented. Logical committed-byte writes are a separate metric."; return; }
        _scale.Text = $"{(_metric.SelectedIndex == 0 ? "100%" : Rate(max))} maximum · 0 baseline · Observed {_from.LocalDateTime:HH:mm:ss}–{now.LocalDateTime:HH:mm:ss} · {_shown.Length} samples";
        foreach (var line in series) {
            var brush = new SolidColorBrush(Rapid.App.Services.AppearanceColors.Parse(line.Color, Microsoft.UI.Colors.DeepSkyBlue));
            var segment = new List<Point>(); DateTimeOffset? previous = null;
            void Flush() {
                if (segment.Count == 0) return;
                var figure = new PathFigure { StartPoint = segment[0], IsClosed = false, IsFilled = false };
                for (var i = 1; i < segment.Count; i++) {
                    var a = segment[i - 1]; var b = segment[i];
                    if (_appearance.SmoothHistory) figure.Segments.Add(new BezierSegment { Point1 = new Point((a.X + b.X) / 2, a.Y), Point2 = new Point((a.X + b.X) / 2, b.Y), Point3 = b });
                    else figure.Segments.Add(new LineSegment { Point = b });
                }
                var geometry = new PathGeometry(); geometry.Figures.Add(figure);
                var stroke = new Microsoft.UI.Xaml.Shapes.Path { Data = geometry, Stroke = brush, StrokeThickness = _appearance.HistoryLineThickness, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                if (line.Label == "Logical write") stroke.StrokeDashArray = new DoubleCollection { 4, 3 };
                _plot.Children.Add(stroke);
                // Thumb-like points: visible fill plus a contrast outline, inset so extrema aren't clipped.
                var step = Math.Max(1, segment.Count / 40);
                for (var i = 0; i < segment.Count; i += step) Marker(segment[i], i == segment.Count - 1 ? _appearance.HistoryDotSize : Math.Max(4, _appearance.HistoryDotSize * .5));
                if (segment.Count > 1 && (segment.Count - 1) % step != 0) Marker(segment[^1], _appearance.HistoryDotSize);
                segment.Clear();
            }
            void Marker(Point point, double size) {
                var marker = new Ellipse { Width = size, Height = size, Fill = brush, Stroke = FormKit.Res("TextFillColorPrimaryBrush"), StrokeThickness = 1 };
                Canvas.SetLeft(marker, point.X - size / 2); Canvas.SetTop(marker, point.Y - size / 2); _plot.Children.Add(marker);
            }
            foreach (var sample in _shown) {
                if (previous is { } prior && (sample.Time - prior).TotalSeconds > 3 || line.Read(sample) is null) Flush();
                previous = sample.Time;
                if (line.Read(sample) is not { } value) continue;
                segment.Add(new Point(inset + Math.Clamp((sample.Time - _from).TotalSeconds / _duration, 0, 1) * w, inset + h * (1 - Math.Clamp(value / max, 0, 1))));
            }
            Flush();
        }
        if (_shown.Length > 0) {
            var latest = _shown[^1];
            _hover.Text = Describe(latest) + (_shown.Length == 1 ? " · One observed sample; no prior history inferred." : "");
            if (_metric.SelectedIndex == 6) _legend.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = "Physical read/write: unavailable" });
        }
    }
}
