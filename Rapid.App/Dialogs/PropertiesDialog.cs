using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;
using System.Text;

namespace Rapid.App.Dialogs;

/// <summary>
/// Everything Rapid knows about one download. Shown in a separate native sidebar utility window;
/// the window form is kept for the debug capture path.
///
/// A two-column sheet of selectable text rather than a column of read-only text boxes: the
/// point of the window is that the address and headers can be copied when something needs
/// debugging, and selectable text does that without nine input borders stacked on top of
/// one another. Empty fields are left out rather than shown blank.
/// </summary>
public sealed class PropertiesDialog : UserControl, IWindowForm, IWindowFormChrome
{
    public string PrimaryText => "Close";
    public string? SecondaryText => null;
    public string? CancelText => null;
    public bool AccentPrimary => false;
    public bool CanPrimary => true;
    public bool CanSecondary => false;
    public Thickness BodyPadding => new(16, 8, 16, 14);
    public UIElement? FooterStart { get; }

    /// <param name="embedded">For the details pane: fills its width, stacks each label
    /// over its value, and carries its own copy button since there is no footer.</param>
    public PropertiesDialog(DownloadItem item, bool embedded = false, DownloadService? downloads = null)
    {
        _embedded = embedded;
        HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;

        var tile = new ShellFileIcon { FileName = item.Name, Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Top };

        var title = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Selectable(item.Name, 14, semiBold: true));
        var summary = new TextBlock
        {
            Text = SummaryOf(item),
            FontSize = 12,
            Foreground = Visuals.StatusBrush(item.Status),
        };
        title.Children.Add(summary);

        if (embedded)
            title.Children[0].SetValue(TextBlock.MaxLinesProperty, 4);

        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(tile);
        Grid.SetColumn(title, 1);
        header.Children.Add(title);

        var sheet = new Grid { ColumnSpacing = 14, RowSpacing = 0 };
        sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = embedded ? new GridLength(0) : new GridLength(108) });
        sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var liveStatus = Add(sheet, "Status", item.DetailLine);
        Add(sheet, "File name", item.Name);
        Add(sheet, "File type", string.IsNullOrEmpty(Path.GetExtension(item.Name)) ? "File (no extension)" : Path.GetExtension(item.Name).ToUpperInvariant() + " file · Windows association icon");
        Add(sheet, "Category", item.Category);
        string Size() => item.TotalBytes is { } total ? $"{DownloadItem.FormatBytes(total)} ({total:N0} bytes)" : "Not reported by source";
        var liveSize = Add(sheet, "Size", Size());
        var liveReceived = Add(sheet, "Received", $"{DownloadItem.FormatBytes(item.BytesCompleted)} ({item.BytesCompleted:N0} bytes)");
        Add(sheet, "Full path", item.ResolvedPath);
        if (item.IsExternal) { Add(sheet, "Owner", "Headless CLI (read-only in app)"); Add(sheet, "CLI session", item.ExternalSessionId); }
        Add(sheet, "Saved in", item.TargetDirectory);
        var liveCompleted = Add(sheet, "Completed", item.CompletedAt?.LocalDateTime.ToString("f") ?? (item.IsComplete ? "Not recorded for this download" : "Not finished"));
        KeepCurrent(item, liveStatus, summary, () => {
            if (liveSize is not null) liveSize.Text = Size();
            if (liveReceived is not null) liveReceived.Text = $"{DownloadItem.FormatBytes(item.BytesCompleted)} ({item.BytesCompleted:N0} bytes)";
            if (liveCompleted is not null) liveCompleted.Text = item.CompletedAt?.LocalDateTime.ToString("f") ?? (item.IsComplete ? "Not recorded for this download" : "Not finished");
        });
        Add(sheet, "Address", item.Url, maxLines: 3);
        Add(sheet, "Added", item.Added.LocalDateTime.ToString("d MMMM yyyy, HH:mm"));
        Add(sheet, "Kind", item.IsTorrent ? "Native BitTorrent (MonoTorrent)" : item.IsStream ? "Streaming media, through ffmpeg" : $"HTTP, up to {item.Connections} connections");
        Add(sheet, "Proxy", item.ProxyDescription);
        Add(sheet, "Content type", item.Mime);
        Add(sheet, "Visibility", item.IsHidden ? "Hidden from the main list" : "Visible in the main list");
        Add(sheet, "Referrer", item.Referrer, maxLines: 2);
        Add(sheet, "Cookies", string.IsNullOrEmpty(item.Cookie) ? null : $"{item.Cookie.Split(';').Length} sent from the browser");
        Add(sheet, "Headers", DescribeHeaders(item), mono: true);

        var copy = new Button { Content = "Copy address", MinWidth = 80 };
        copy.Click += (_, _) =>
        {
            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(item.Url);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        };
        var panel = new StackPanel { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Stretch };
        panel.Children.Add(header);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var open = new Button { Content = "Open file", IsEnabled = item.IsComplete };
        var folder = new Button { Content = "Open folder" };
        var actionResult = Selectable("", 12);
        open.Click += async (_, _) => {
            try { if (item.ResolvedPath is { } path) { var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path); await Windows.System.Launcher.LaunchFileAsync(file); } }
            catch (Exception ex) { actionResult.Text = "Could not open file: " + ex.Message; }
        };
        folder.Click += async (_, _) => {
            try { var directory = await Windows.Storage.StorageFolder.GetFolderFromPathAsync(item.TargetDirectory); await Windows.System.Launcher.LaunchFolderAsync(directory); }
            catch (Exception ex) { actionResult.Text = "Could not open folder: " + ex.Message; }
        };
        actions.Children.Add(open); actions.Children.Add(folder); actions.Children.Add(copy);
        panel.Children.Add(actions); panel.Children.Add(actionResult);
        panel.Children.Add(new Border
        {
            Background = FormKit.Res("RapidCardBrush"),
            BorderBrush = FormKit.Res("RapidCardBorderBrush"),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 4, 14, 4),
            Child = sheet,
        });



        if (embedded)
        {
            // The pane scrolls itself, and has no footer for the button to live in.
            copy.HorizontalAlignment = HorizontalAlignment.Left;
            // Copy action lives with the file actions above.
            Content = panel;
            return;
        }

        FooterStart = null;
        // Metadata only: one asynchronous stat on opening, never hash/thumbnail/recursive scan.
        var disk = Selectable("Reading file properties…", 12.5);
        panel.Children.Add(new TextBlock { Text = "On disk", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(disk);
        var diskLoaded = false;
        disk.Loaded += async (_, _) => {
            if (diskLoaded) return; diskLoaded = true;
            var path = item.ResolvedPath;
            disk.Text = await Task.Run(() => {
                try {
                    if (string.IsNullOrEmpty(path)) return "No output path has been assigned.";
                    var file = new FileInfo(path);
                    if (!file.Exists) return item.IsComplete ? "File is missing or was moved outside Rapid." : "Output file is not on disk yet.";
                    return $"Size on file: {DownloadItem.FormatBytes(file.Length)} ({file.Length:N0} bytes)\nCreated: {file.CreationTime:f}\nModified: {file.LastWriteTime:f}\nAttributes: {file.Attributes}";
                } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return "File properties unavailable: " + ex.Message; }
            });
        };
        var general = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = TorrentInspectorTabs.Build(item, general, downloads, this);
    }

    /// <summary>
    /// The headers this download actually sends.
    ///
    /// The Authorization value is named but never printed. A properties window is the sort
    /// of thing people screenshot when asking for help, and a base64 Basic header is the
    /// password in a thin disguise. Cookies are counted rather than shown for the same reason.
    /// </summary>
    private static string DescribeHeaders(DownloadItem item)
    {
        var headers = new StringBuilder();

        if (!string.IsNullOrEmpty(item.UserAgent))
            headers.AppendLine($"User-Agent: {item.UserAgent}");

        if (!string.IsNullOrEmpty(item.Referrer))
            headers.AppendLine($"Referer: {item.Referrer}");

        if (!string.IsNullOrEmpty(item.Username) || SiteCredentials.For(item.Url) is not null)
            headers.AppendLine("Authorization: sent on server challenge (credentials not shown)");

        // Captured from the browser. Names always, values only for the few known to carry
        // nothing secret -- the same list that is allowed to be saved to disk.
        if (item.Headers is { Count: > 0 } captured)
        {
            var safe = DownloadStore.KeepableHeaders(captured) ?? [];
            foreach (var (name, value) in captured.OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase))
                headers.AppendLine(safe.ContainsKey(name) ? $"{name}: {value}" : $"{name}: (from the browser, not shown)");
        }

        return headers.ToString().TrimEnd();
    }

    private readonly bool _embedded;

    /// <summary>Adds one label and value row to the sheet, skipping an empty value.</summary>
    /// <param name="sheet">The two-column grid the rows go into.</param>
    /// <param name="label">The left-hand caption.</param>
    /// <param name="value">What is shown; nothing is added when it is blank.</param>
    /// <param name="mono">Monospaced, for addresses and headers.</param>
    /// <param name="maxLines">Signed download links run to a dozen lines; three is enough to
    /// recognise one, and Copy address in the footer takes the whole thing.</param>
    private static string SummaryOf(DownloadItem item) =>
        $"{item.Category}  ·  {item.StatusLabel}"
        + (item.TotalBytes is { } size ? $"  ·  {DownloadItem.FormatBytes(size)}" : "");

    /// <summary>
    /// The pane stays open beside a running download, so a snapshot would freeze its numbers
    /// at the moment of selection while the row next to it kept moving. It listens only while
    /// on screen; a closed pane holds no reference to the item.
    /// </summary>
    private void KeepCurrent(DownloadItem item, TextBlock? status, TextBlock summary, Action update)
    {
        var queued = false;
        var listening = false;
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is not (nameof(DownloadItem.DetailLine) or nameof(DownloadItem.Status)))
                return;

            if (queued) return;
            queued = true;
            if (!DispatcherQueue.TryEnqueue(() =>
            {
                queued = false;
                if (!listening) return;
                if (status is not null)
                    status.Text = item.DetailLine;
                update();
                summary.Text = SummaryOf(item);
                summary.Foreground = Visuals.StatusBrush(item.Status);
            })) queued = false;
        }

        Loaded += (_, _) => { listening = true; item.PropertyChanged += Changed; update(); summary.Text = SummaryOf(item); if (status is not null) status.Text = item.DetailLine; };
        Unloaded += (_, _) => { listening = false; item.PropertyChanged -= Changed; };
    }

    private TextBlock? Add(Grid sheet, string label, string? value, bool mono = false, int maxLines = 0)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // The pane is too narrow for a label column, so each label sits over its value.
        if (_embedded)
        {
            var at = sheet.RowDefinitions.Count;
            sheet.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var block = new StackPanel { Spacing = 2, Margin = new Thickness(0, 8, 0, 8) };
            block.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = FormKit.Res("TextFillColorSecondaryBrush"),
            });
            var shown = Selectable(value, 12.5);
            if (mono) { shown.FontFamily = new FontFamily("Consolas"); shown.FontSize = 11.5; }
            if (maxLines > 0)
            {
                shown.MaxLines = maxLines;
                shown.TextTrimming = TextTrimming.CharacterEllipsis;
                ToolTipService.SetToolTip(shown, value);
            }
            block.Children.Add(shown);
            Grid.SetRow(block, at);
            Grid.SetColumnSpan(block, 2);
            sheet.Children.Add(block);

            if (at > 0)
            {
                var rule = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Background = FormKit.Res("RapidDividerBrush") };
                Grid.SetRow(rule, at);
                Grid.SetColumnSpan(rule, 2);
                sheet.Children.Add(rule);
            }
            return shown;
        }

        var row = sheet.RowDefinitions.Count;
        sheet.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var name = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = FormKit.Res("TextFillColorSecondaryBrush"),
            Margin = new Thickness(0, 8, 0, 8),
        };
        Grid.SetRow(name, row);
        sheet.Children.Add(name);

        var text = Selectable(value, 12.5);
        text.Margin = new Thickness(0, 8, 0, 8);
        if (mono) { text.FontFamily = new FontFamily("Consolas"); text.FontSize = 11.5; }
        if (maxLines > 0)
        {
            text.MaxLines = maxLines;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTipService.SetToolTip(text, value);
        }
        Grid.SetRow(text, row);
        Grid.SetColumn(text, 1);
        sheet.Children.Add(text);

        // A hairline above every row but the first, spanning both columns.
        if (row > 0)
        {
            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Background = FormKit.Res("RapidDividerBrush"), Margin = new Thickness(0, 0, 0, 0) };
            Grid.SetRow(line, row);
            Grid.SetColumnSpan(line, 2);
            sheet.Children.Add(line);
        }
        return text;
    }

    private static TextBlock Selectable(string text, double size, bool semiBold = false) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = semiBold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };
}
