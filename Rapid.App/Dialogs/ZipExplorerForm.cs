using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;
namespace Rapid.App.Dialogs;
public sealed class ZipExplorerForm : UserControl, IWindowForm
{
    public string PrimaryText => "Close";
    public string? SecondaryText => null;
    public string? CancelText => null;
    public bool AccentPrimary => false;
    public bool CanPrimary => true;
    public bool CanSecondary => false;
    public ZipExplorerForm(nint owner)
    {
        string? archive = null; RemoteZipListing? remote = null; CancellationTokenSource? work = null;
        var path = new TextBox { Header = "Local ZIP archive", IsReadOnly = true };
        var url = new TextBox { Header = "Remote ZIP URL (experimental)", PlaceholderText = "https://example.com/archive.zip" };
        var inspectRemote = new Button { Content = "Inspect remote ZIP" };
        var target = new TextBox { Header = "Destination folder", IsReadOnly = true };
        var results = new ListView { SelectionMode = ListViewSelectionMode.Multiple, Height = 280 };
        var pick = new Button { Content = "Open ZIP…" }; var folder = new Button { Content = "Choose destination…" };
        var extract = new Button { Content = "Download / extract selected", IsEnabled = false }; var cancel = new Button { Content = "Cancel", IsEnabled = false };
        var all = new Button { Content = "Select all" }; all.Click += (_, _) => results.SelectAll();
        var status = Hint("Nothing is read until you open an archive. Nothing is extracted until you select entries and choose Extract selected.");
        void State() { pick.IsEnabled = folder.IsEnabled = inspectRemote.IsEnabled = url.IsEnabled = work is null; results.IsEnabled = all.IsEnabled = work is null; extract.IsEnabled = work is null && (archive is not null || remote is not null) && target.Text.Length > 0 && results.SelectedItems.Count > 0; cancel.IsEnabled = work is not null; }
        results.SelectionChanged += (_, _) => State();
        cancel.Click += (_, _) => work?.Cancel(); Unloaded += (_, _) => work?.Cancel();
        async Task Perform(Func<CancellationToken, Task> action) {
            if (work is not null) return;
            using var local = work = new CancellationTokenSource(); State();
            try { await action(local.Token); }
            catch (OperationCanceledException) { status.Text = "Cancelled. No new extraction folder was published."; }
            catch (Exception ex) when (ex is InvalidDataException or HttpRequestException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException) { status.Text = "ZIP operation failed: " + ex.Message; }
            finally { work = null; State(); }
        }
        pick.Click += async (_, _) => await Perform(async token => {
            var picker = new Windows.Storage.Pickers.FileOpenPicker(); picker.FileTypeFilter.Add(".zip"); WinRT.Interop.InitializeWithWindow.Initialize(picker, owner);
            if (await picker.PickSingleFileAsync() is not { } file) return;
            archive = null; remote = null; results.ItemsSource = null; path.Text = file.Path; status.Text = "Inspecting archive…";
            var members = await ZipExplorer.InspectAsync(file.Path, token); token.ThrowIfCancellationRequested();
            archive = file.Path; results.ItemsSource = members; status.Text = $"{members.Length} selectable files. Expanded total: {DownloadItem.FormatBytes(members.Sum(m => m.Length))}. Nothing extracted.";
        });
        inspectRemote.Click += async (_, _) => await Perform(async token => {
            if (!Uri.TryCreate(url.Text.Trim(), UriKind.Absolute, out var address)) throw new ArgumentException("Enter a direct public HTTPS ZIP URL.");
            archive = null; remote = null; results.ItemsSource = null; path.Text = "Remote archive"; status.Text = "Reading remote ZIP directory using byte ranges…";
            var listing = await RemoteZipExplorer.InspectAsync(address, token); token.ThrowIfCancellationRequested();
            remote = listing; results.ItemsSource = listing.Members;
            status.Text = $"{listing.Members.Count} files in {DownloadItem.FormatBytes(listing.ArchiveBytes)} archive. Select files, then Download / extract selected. No full-archive fallback.";
        });
        folder.Click += async (_, _) => await Perform(async token => {
            var picker = new Windows.Storage.Pickers.FolderPicker(); picker.FileTypeFilter.Add("*"); WinRT.Interop.InitializeWithWindow.Initialize(picker, owner);
            if (await picker.PickSingleFolderAsync() is { } selected) target.Text = selected.Path;
        });
        extract.Click += async (_, _) => await Perform(async token => {
            var members = results.SelectedItems.Cast<ZipMember>().ToArray();
            var currentWork = work;
            var progress = new Progress<string>(text => { if (ReferenceEquals(work, currentWork)) status.Text = text; });
            var output = remote is { } listing
                ? await RemoteZipExplorer.ExtractAsync(listing, members, target.Text, progress, token)
                : await ZipExplorer.ExtractAsync(archive!, members, target.Text, progress, token);
            status.Text = "Extracted into a new folder (no existing file overwritten):\n" + output;
        });
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new StackPanel { Spacing = 12, Children = {
            Hint("Experimental selective ZIP explorer. Select only the entries you need. Maximum archive 2 GiB; total expanded content 1 GiB; 10,000 entries; compression ratio 200:1. Unsafe paths, links, collisions and CRC mismatches are rejected. ZIP64, split, encrypted and unsupported archives fail; no passwords or auto-execution. Remote mode requires a direct public HTTPS URL, exact byte-range support and a stable strong ETag. No redirects, cookies, proxy, authentication or full-download fallback. Metadata and nearby bytes may also be fetched. Network budgets: 16 MiB inspection, 256 MiB extraction; use a normal download for larger selections. This explicit lab tool runs outside the transfer queue, proxy and bandwidth caps; no resume or saved remote session. CRC detects corruption, not authenticity."),
            path, pick, url, inspectRemote, target, folder, results,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { all, extract, cancel } }, status
        } } };
    }
}
