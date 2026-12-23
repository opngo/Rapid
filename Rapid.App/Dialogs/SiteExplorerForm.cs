using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;
namespace Rapid.App.Dialogs;

public sealed class SiteExplorerForm : UserControl, IButtonStateWindowForm
{
    public string PrimaryText => "Review selected links";
    public string? SecondaryText => null;
    public string? CancelText => "Close";
    public bool AccentPrimary => true;
    public bool CanPrimary => _work is null && _results.SelectedItems.Count > 0;
    public bool CanSecondary => false;
    public event EventHandler? ButtonStateChanged;
    private readonly ListView _results = new() { SelectionMode = ListViewSelectionMode.Multiple, Height = 220 };
    private CancellationTokenSource? _work;
    public string[] SelectedUrls => _results.SelectedItems.Cast<string>().ToArray();
    public SiteExplorerForm()
    {
        var url = new TextBox { Header = "Start page", PlaceholderText = "https://example.com/files/" };
        var extensions = new TextBox { Header = "File extensions (comma separated)", Text = "jpg,png,pdf,zip" };
        var pages = new NumberBox { Header = "Maximum pages (1–50)", Minimum = 1, Maximum = 50, Value = 10 };
        var depth = new NumberBox { Header = "Link depth (0–3)", Minimum = 0, Maximum = 3, Value = 1 };
        var run = new Button { Content = "Discover links" }; var cancel = new Button { Content = "Stop", IsEnabled = false };
        var all = new Button { Content = "Select all results" }; all.Click += (_, _) => _results.SelectAll();
        var status = Hint("No request is made until you choose Discover links.");
        _results.SelectionChanged += (_, _) => ButtonStateChanged?.Invoke(this, EventArgs.Empty);
        cancel.Click += (_, _) => _work?.Cancel();
        Unloaded += (_, _) => _work?.Cancel();
        run.Click += async (_, _) => {
            if (_work is not null) return;
            if (!Uri.TryCreate(url.Text, UriKind.Absolute, out var start) || !double.IsFinite(pages.Value) || !double.IsFinite(depth.Value)) { status.Text = "Enter a valid HTTP(S) start URL and page/depth limits."; return; }
            using var work = _work = new CancellationTokenSource(); run.IsEnabled = false; cancel.IsEnabled = true; _results.ItemsSource = null;
            ButtonStateChanged?.Invoke(this, EventArgs.Empty);
            try {
                var progress = new Progress<string>(text => { if (ReferenceEquals(_work, work) && !work.IsCancellationRequested) status.Text = text; });
                var options = new SiteExplorerOptions(start, extensions.Text, (int)pages.Value, (int)depth.Value);
                var result = await Task.Run(() => SiteExplorer.DiscoverAsync(options, progress, work.Token), work.Token);
                _results.ItemsSource = result.Files;
                status.Text = $"Found {result.Files.Length} matching links across {result.Pages} HTML pages. Nothing downloaded.\n" + string.Join("\n", result.Notes);
            } catch (OperationCanceledException) { status.Text = "Discovery stopped or reached its two-minute time limit. Nothing downloaded."; }
            catch (Exception ex) when (ex is ArgumentException or HttpRequestException or System.Text.RegularExpressions.RegexMatchTimeoutException or IOException) { status.Text = "Discovery stopped: " + ex.Message; }
            finally { _work = null; run.IsEnabled = true; cancel.IsEnabled = false; ButtonStateChanged?.Invoke(this, EventArgs.Empty); }
        };
        Content = new ScrollViewer { Content = new StackPanel { Spacing = 12, Children = {
            Hint("Static HTML discovery only, limited to this origin and the start page's directory. Honors robots restrictions conservatively. No scripts, login cookies, redirects, private-network destinations or automatic downloads. Select links below, then review the ordinary batch dialog. This does not create an offline website copy."),
            url, extensions, pages, depth,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { run, cancel, all } }, status, _results
        } }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}
