using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;
using Windows.ApplicationModel.DataTransfer;

namespace Rapid.App.Dialogs;

internal static class TransferInspectorPanels
{
    private static TextBlock Text(string text = "") => new() { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontSize = 13 };
    private static void Copy(string text) { var package = new DataPackage(); package.SetText(text); Clipboard.SetContent(package); }
    public static FrameworkElement Network(DownloadItem item, DownloadService? downloads)
    {
        var facts = Text(); var result = Text();
        var limit = new NumberBox { Header = "This download's limit (KiB/s; 0 = unlimited)", Minimum = 0, Maximum = 1_048_576,
            Value = item.SpeedLimitBytesPerSecond / 1024d, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var apply = new Button { Content = "Apply limit", IsEnabled = downloads is not null && !item.IsTorrent && !item.IsSiteVideo && !item.IsStream };
        apply.Click += (_, _) => {
            try {
                if (!double.IsFinite(limit.Value)) { result.Text = "Enter a valid limit."; return; }
                downloads!.SetItemSpeedLimit(item, (long)(Math.Clamp(limit.Value, 0, 1_048_576) * 1024));
                result.Text = "Saved. Applies to subsequent HTTP/FTP byte reservations; the aggregate limit still applies. Existing waits may finish first.";
            } catch (Exception ex) { result.Text = ex.Message; }
        };
        var copy = new Button { Content = "Copy redacted diagnostics" };
        copy.Click += (_, _) => { Copy(TransferDiagnostics.Report(item)); result.Text = "Copied without URLs, paths, filenames, credentials, raw errors or headers."; };
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Network & limits", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(facts); panel.Children.Add(limit); panel.Children.Add(apply);
        panel.Children.Add(Text("Resume still requires a valid local resume record and an unchanged server entity; range support alone is not a guarantee. The per-file limit currently supports Rapid's native HTTP/FTP engines, not yt-dlp, ffmpeg streams or torrents. Zero removes only this file's cap; it never disables the global limit. A configured connection maximum is not a live socket count."));
        panel.Children.Add(copy); panel.Children.Add(result);
        void Update() {
            var http = item.HttpFacts;
            facts.Text = $"Transfer: {item.StatusLabel}\nConfigured maximum: {item.Connections} connections\nPer-file limit: {(item.SpeedLimitBytesPerSecond == 0 ? "Unlimited" : DownloadItem.FormatBytes(item.SpeedLimitBytesPerSecond) + "/s")}\n"
                + (http is null ? "HTTP metadata has not been observed in this app session. No new network request is made just by opening this page."
                    : $"\nLast observed origin: {http.Origin}\nObserved: {http.ObservedAt.LocalDateTime:G}\nByte ranges: {(http.SupportsRanges ? "Supported" : "Not supported")}\nSegmentation: {(http.CanSegment ? "Available" : "Unavailable")}\nResume validator: {(http.HasValidator ? "Present (value not displayed)" : "Not reported; resume may need a restart")}\nReported size: {(http.Length is { } length ? DownloadItem.FormatBytes(length) : "Unknown")}\nLast-Modified: {http.LastModified?.LocalDateTime.ToString("G") ?? "Not reported"}\nMirror route: {(http.Mirror ? "Yes" : "No")}");
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; var dirty = true;
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName is nameof(DownloadItem.Status) or nameof(DownloadItem.HttpFacts) or nameof(DownloadItem.SpeedLimitBytesPerSecond)) dirty = true; }
        timer.Tick += (_, _) => { if (dirty && panel.XamlRoot?.IsHostVisible == true) { dirty = false; Update(); } };
        panel.Loaded += (_, _) => { item.PropertyChanged += Changed; Update(); timer.Start(); };
        panel.Unloaded += (_, _) => { timer.Stop(); item.PropertyChanged -= Changed; };
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
    public static FrameworkElement Segments(DownloadItem item)
    {
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        var summary = Text();
        var map = new Canvas { Height = 22, HorizontalAlignment = HorizontalAlignment.Stretch };
        var rows = Text(); rows.FontFamily = new FontFamily("Consolas");
        panel.Children.Add(new TextBlock { Text = "HTTP segments", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(summary); panel.Children.Add(map); panel.Children.Add(rows);
        panel.Children.Add(Text("Actual native HTTP range snapshots, not torrent pieces. Colored spans show committed bytes at their file offsets; empty gaps are not downloaded. Ranges can split or be reassigned dynamically, so row numbers are snapshot positions, not stable socket IDs. Incomplete rows are not necessarily live connections. HTTP connection pooling is managed by the transport; login/reuse counts are not measured. FTP and external engines do not expose these ranges."));
        void Update() {
            var segments = item.HttpSegments;
            var running = item.Status == DownloadStatus.Downloading;
            summary.Text = $"{item.StatusLabel} · {item.SizeText} · {item.PercentText}\nTransfer rate: {DownloadItem.FormatBytes((long)item.BytesPerSecond)}/s\n" +
                (segments.Length == 0 ? "No segmented HTTP snapshot is available in this session. The server may not support ranges, or this transfer uses another engine." :
                $"Observed ranges: {segments.Length} · {(running ? "Last sampled active connections: " + item.HttpActiveConnections : "Last snapshot retained; no live connection count implied")}\nResume validator: {(item.HttpFacts?.HasValidator == true ? "Observed" : "Not observed")}");
            map.Children.Clear();
            var total = item.TotalBytes ?? 0; var width = map.ActualWidth;
            if (total > 0 && width > 0) foreach (var range in segments) {
                var end = Math.Clamp(range.End, range.Start, total - 1);
                var committed = Math.Clamp(range.Completed, 0, end - range.Start + 1);
                if (committed == 0) continue;
                var block = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = Math.Max(1, width * committed / total), Height = 22, Fill = FormKit.Res("AccentFillColorDefaultBrush") };
                Canvas.SetLeft(block, width * range.Start / total); map.Children.Add(block);
            }
            rows.Text = segments.Length == 0 ? "" : "Range   Bytes written   State / inclusive byte offsets\n" + string.Join("\n", segments.Take(256).Select((range, index) =>
                $"{index + 1,5}   {DownloadItem.FormatBytes(range.Completed),13}   {(range.Completed >= range.End - range.Start + 1 ? "Complete" : range.Orphaned ? "Awaiting reassignment" : "Incomplete")}  {range.Start:N0}–{range.End:N0}")) + (segments.Length > 256 ? "\nShowing first 256 ranges; map includes all observed ranges." : "");
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => { if (panel.XamlRoot?.IsHostVisible == true) Update(); };
        panel.Loaded += (_, _) => { Update(); timer.Start(); };
        panel.Unloaded += (_, _) => timer.Stop();
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    public static FrameworkElement Integrity(DownloadItem item)
    {
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "File integrity", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(Text("Read the actual completed file and compare it with a checksum from a trusted publisher. Nothing is read automatically. MD5 and SHA-1 detect accidental corruption but are not strong authenticity checks. Hashing does not scan for malware or repair torrent pieces."));
        var algorithm = new ComboBox { Header = "Algorithm", ItemsSource = new[] { "SHA-256", "SHA-512", "SHA-1", "MD5" }, SelectedIndex = 0 };
        var expected = new TextBox { Header = "Expected checksum (optional)", PlaceholderText = "Paste a publisher checksum or leave blank to calculate", FontFamily = new FontFamily("Consolas") };
        var import = new Button { Content = "Import checksum list (experimental)…" };
        var run = new Button { Content = "Calculate / verify" }; var cancel = new Button { Content = "Cancel", IsEnabled = false };
        var copy = new Button { Content = "Copy digest", IsEnabled = false }; var output = Text();
        panel.Children.Add(algorithm); panel.Children.Add(expected); panel.Children.Add(import);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { run, cancel, copy } }); panel.Children.Add(output);
        CancellationTokenSource? work = null; string? digest = null; var generation = 0;
        void Availability() => import.IsEnabled = run.IsEnabled = work is null && item.IsComplete && !item.IsTorrent;
        panel.Loaded += (_, _) => { Availability(); if (!item.IsComplete) output.Text = "Complete the transfer before verifying the file."; else if (item.IsTorrent) output.Text = "This torrent may contain multiple files. Per-file/torrent piece rechecking is planned; no single-file digest is implied."; };
        panel.Unloaded += (_, _) => { generation++; work?.Cancel(); };
        cancel.Click += (_, _) => work?.Cancel();
        copy.Click += (_, _) => { if (digest is not null) Copy(digest); };
        import.Click += async (_, _) => {
            if (work is not null || !item.IsComplete || item.IsTorrent || item.ResolvedPath is not { } path) return;
            var local = work = new CancellationTokenSource(); var current = ++generation;
            Availability(); cancel.IsEnabled = true;
            try {
                var picker = new Windows.Storage.Pickers.FileOpenPicker(); picker.FileTypeFilter.Add("*");
                var owner = Microsoft.UI.Win32Interop.GetWindowFromWindowId(panel.XamlRoot.ContentIslandEnvironment.AppWindowId);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, owner);
                if (await picker.PickSingleFileAsync() is not { } file) return;
                var entry = await ChecksumManifest.ImportAsync(file.Path, System.IO.Path.GetFileName(path), local.Token);
                local.Token.ThrowIfCancellationRequested(); if (current != generation) return;
                expected.Text = entry.Digest; algorithm.SelectedIndex = entry.Algorithm switch { Checksum.Kind.Sha512 => 1, Checksum.Kind.Sha1 => 2, Checksum.Kind.Md5 => 3, _ => 0 };
                digest = null; copy.IsEnabled = false;
                output.Text = "Imported " + Checksum.Label(entry.Algorithm) + " for " + entry.Name + ". Nothing hashed yet. Choose Calculate / verify. Only plain basenames in bounded UTF-8 GNU/BSD lists are supported; trust the publisher independently.";
            } catch (OperationCanceledException) { if (current == generation) output.Text = "Checksum import cancelled."; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException) { if (current == generation) output.Text = "Could not import checksum list: " + ex.Message; }
            finally { local.Dispose(); work = null; cancel.IsEnabled = false; Availability(); }
        };
        run.Click += async (_, _) => {
            if (!item.IsComplete || item.ResolvedPath is not { } path || work is not null) return;
            var pasted = expected.Text; var type = string.IsNullOrWhiteSpace(pasted)
                ? algorithm.SelectedIndex switch { 1 => Checksum.Kind.Sha512, 2 => Checksum.Kind.Sha1, 3 => Checksum.Kind.Md5, _ => Checksum.Kind.Sha256 }
                : Checksum.Detect(pasted);
            if (type is null) { output.Text = "That is not a supported hexadecimal checksum."; return; }
            var local = work = new CancellationTokenSource(); var current = ++generation; var lastPercent = -1;
            run.IsEnabled = import.IsEnabled = false; cancel.IsEnabled = true; copy.IsEnabled = false; digest = null;
            try {
                var progress = new Progress<double>(fraction => { var percent = (int)(fraction * 100); if (current == generation && percent != lastPercent) { lastPercent = percent; output.Text = $"Reading file… {percent}%"; } });
                var value = await Checksum.ComputeAsync(path, type.Value, progress, local.Token);
                if (local.IsCancellationRequested) throw new OperationCanceledException(local.Token);
                generation++; digest = value;
                output.Text = (string.IsNullOrWhiteSpace(pasted) ? "Calculated" : Checksum.Matches(pasted, value) ? "Matches publisher checksum" : "DOES NOT MATCH publisher checksum") + $"\n{Checksum.Label(type.Value)}: {value}";
                copy.IsEnabled = true; item.RecordEvent("File checksum calculated (" + Checksum.Label(type.Value) + ")");
            } catch (OperationCanceledException) { generation++; output.Text = "Verification cancelled. File was not changed."; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { generation++; output.Text = "Could not read file: " + ex.Message; }
            finally { local.Dispose(); work = null; cancel.IsEnabled = false; Availability(); }
        };
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}
