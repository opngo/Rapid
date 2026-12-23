using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using MonoTorrent;
using Rapid.Core;

namespace Rapid.App.Dialogs;

/// <summary>Local metadata preview only; no network or download until confirmed.</summary>
public sealed class TorrentAddForm : UserControl, IButtonStateWindowForm
{
    public sealed record Choice(string Path, long Length);
    private readonly TreeView _files = new() { SelectionMode = TreeViewSelectionMode.Multiple, MinHeight = 260, MaxHeight = 470 };
    private readonly TextBox _folder = new() { IsReadOnly = true, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _order = new() { Header = "Piece order", HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _space = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly Choice[] _choices;
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private readonly Dictionary<TreeViewNode, Choice> _leaves = new();
    private readonly nint _owner;
    private bool _rebuilding;
    private long? _freeBytes;
    public string PrimaryText => "Download";
    public string? SecondaryText => "Add for later";
    public string? CancelText => "Cancel";
    public bool AccentPrimary => true;
    public bool CanPrimary => _selected.Count > 0 && Path.IsPathFullyQualified(_folder.Text);
    public bool CanSecondary => CanPrimary;
    public event EventHandler? ButtonStateChanged;
    public string Destination => _folder.Text;
    public string[] SelectedPaths => _choices.Where(c => _selected.Contains(c.Path)).Select(c => c.Path).ToArray();
    public TorrentOrder Order => (TorrentOrder)Math.Max(0, _order.SelectedIndex);

    public static async Task<TorrentAddForm> LoadAsync(string path, string destination, TorrentOrder order, nint owner)
    {
        if (new FileInfo(path).Length > 32 * 1024 * 1024) throw new IOException("Torrent metadata exceeds 32 MiB.");
        var torrent = await Torrent.LoadAsync(path);
        return new TorrentAddForm(torrent, destination, order, owner);
    }

    private TorrentAddForm(Torrent torrent, string destination, TorrentOrder order, nint owner)
    {
        _owner = owner; _folder.Text = destination;
        // RootNodes supplies TreeViewNode objects, not their Content. Explicitly bind
        // the native item container to node.Content instead of rendering node.ToString().
        _files.ItemTemplate = (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load("""
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TreeViewItem Content="{Binding Content}" IsExpanded="{Binding IsExpanded, Mode=TwoWay}" />
            </DataTemplate>
            """);
        _choices = torrent.Files.Select(f => new Choice(f.Path, f.Length)).ToArray();
        foreach (var file in _choices) _selected.Add(file.Path);
        _order.ItemsSource = new[] { "Rarest first", "Sequential", "Random" }; _order.SelectedIndex = (int)order;
        AutomationProperties.SetName(_files, "Torrent folders and files. Check a folder to select its contents.");
        AutomationProperties.SetName(_folder, "Torrent destination folder");
        _files.SelectionChanged += (_, _) => {
            if (_rebuilding) return;
            // Only visible leaves are reconciled. Filtering must never silently uncheck
            // hidden files; the native tree cascades parent selection to descendants.
            foreach (var (node, choice) in _leaves) {
                if (_files.SelectedNodes.Contains(node)) _selected.Add(choice.Path);
                else _selected.Remove(choice.Path);
            }
            UpdateSummary();
        };
        var search = new TextBox { PlaceholderText = "Filter files by name or path…", HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(search, "Filter torrent files");
        search.TextChanged += (_, _) => RebuildTree(search.Text);
        var selectAll = new Button { Content = "Select all" };
        selectAll.Click += (_, _) => { foreach (var file in _choices) _selected.Add(file.Path); RebuildTree(search.Text); };
        var selectNone = new Button { Content = "Select none" };
        selectNone.Click += (_, _) => { _selected.Clear(); RebuildTree(search.Text); };
        var selection = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { selectAll, selectNone } };
        ToolTipService.SetToolTip(selectAll, "Select every file, including files hidden by the filter");
        ToolTipService.SetToolTip(selectNone, "Clear every file, including files hidden by the filter");
        var browse = new Button { Content = new FontIcon { Glyph = "\uE838" }, MinWidth = 36 };
        AutomationProperties.SetName(browse, "Choose download folder");
        ToolTipService.SetToolTip(browse, "Choose download folder");
        browse.Click += async (_, _) => {
            try {
                var picker = new Windows.Storage.Pickers.FolderPicker(); picker.FileTypeFilter.Add("*");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, _owner);
                if (await picker.PickSingleFolderAsync() is { } folder) { _folder.Text = folder.Path; UpdateSpace(); }
                _error.Text = "";
            } catch (Exception ex) { _error.Text = "Could not choose a folder: " + ex.Message; }
            UpdateSummary();
        };
        var folderRow = new Grid { ColumnSpacing = 8 };
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        folderRow.Children.Add(_folder); Grid.SetColumn(browse, 1); folderRow.Children.Add(browse);
        var options = new StackPanel { Spacing = 12, Children = {
            Heading("Save location"), folderRow, _space,
            Heading("Torrent options"), _order,
            new TextBlock { Text = "Download starts immediately. Add for later keeps the torrent paused until you resume it.", FontSize = 12, TextWrapping = TextWrapping.Wrap },
            Heading("Torrent information"),
            new TextBlock { Text = $"{_choices.Length:N0} files · {DownloadItem.FormatBytes(_choices.Sum(f => f.Length))} total", TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Info hash v1: " + (torrent.InfoHashes.V1?.ToHex() ?? "Not present"), FontSize = 12, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Info hash v2: " + (torrent.InfoHashes.V2?.ToHex() ?? "Not present"), FontSize = 12, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = "Only checked files are requested. Shared boundary pieces may contain bytes from adjacent files. Uploads stop when the selected files complete.", FontSize = 12, TextWrapping = TextWrapping.Wrap },
            _error,
        }};
        var filePanel = new StackPanel { Spacing = 10, Children = { Heading("Files to download"), selection, search, _summary, _files } };
        var columns = new Grid { ColumnSpacing = 24 };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        columns.Children.Add(options); Grid.SetColumn(filePanel, 1); columns.Children.Add(filePanel);
        // Stack at narrow widths; no forced desktop-width minimum on small displays.
        SizeChanged += (_, args) => {
            var narrow = args.NewSize.Width < 720;
            columns.RowDefinitions.Clear();
            columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(filePanel, narrow ? 0 : 1); Grid.SetRow(filePanel, narrow ? 1 : 0);
            Grid.SetColumnSpan(options, narrow ? 2 : 1); Grid.SetColumnSpan(filePanel, narrow ? 2 : 1);
            filePanel.Margin = narrow ? new Thickness(0, 20, 0, 0) : new Thickness(0);
        };
        Content = new StackPanel { Spacing = 20, Children = {
            new TextBlock { Text = torrent.Name, FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, columns,
        }};
        RebuildTree(""); UpdateSpace(); UpdateSummary();
    }

    private static TextBlock Heading(string text) => new() { Text = text, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };

    private void RebuildTree(string filter)
    {
        _rebuilding = true;
        try {
            _files.RootNodes.Clear(); _leaves.Clear();
            var folders = new Dictionary<string, TreeViewNode>(StringComparer.Ordinal);
            foreach (var file in _choices.Where(c => c.Path.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase))) {
                var parts = file.Path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
                TreeViewNode? parent = null;
                var key = "";
                for (var i = 0; i < parts.Length - 1; i++) {
                    key += "/" + parts[i];
                    if (!folders.TryGetValue(key, out var folder)) {
                        folder = new TreeViewNode { Content = FileLabel(parts[i], null, true), IsExpanded = filter.Length > 0 || i == 0 };
                        folders[key] = folder;
                        if (parent is null) _files.RootNodes.Add(folder); else parent.Children.Add(folder);
                    }
                    parent = folder;
                }
                var leaf = new TreeViewNode { Content = FileLabel(parts.LastOrDefault() ?? file.Path, file.Length, false) };
                _leaves[leaf] = file;
                if (parent is null) _files.RootNodes.Add(leaf); else parent.Children.Add(leaf);
            }
            foreach (var (node, file) in _leaves) if (_selected.Contains(file.Path)) _files.SelectedNodes.Add(node);
        } finally { _rebuilding = false; }
        UpdateSummary();
    }

    private static StackPanel FileLabel(string name, long? length, bool folder)
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        label.Children.Add(new FontIcon { Glyph = folder ? "\uE8B7" : "\uE8A5", FontSize = 16 });
        label.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 320 });
        if (length is { } bytes) label.Children.Add(new TextBlock { Text = DownloadItem.FormatBytes(bytes), Opacity = .7, FontSize = 12 });
        AutomationProperties.SetName(label, name + (length is { } size ? ", " + DownloadItem.FormatBytes(size) : ", folder"));
        ToolTipService.SetToolTip(label, name);
        return label;
    }

    private void UpdateSpace()
    {
        _freeBytes = null;
        try {
            var root = Path.GetPathRoot(_folder.Text);
            if (!string.IsNullOrEmpty(root)) _freeBytes = new DriveInfo(root).AvailableFreeSpace;
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
    }

    private void UpdateSummary()
    {
        var bytes = _choices.Where(c => _selected.Contains(c.Path)).Sum(c => c.Length);
        _summary.Text = $"{_selected.Count:N0} / {_choices.Length:N0} files selected · {DownloadItem.FormatBytes(bytes)} · {_leaves.Count:N0} shown";
        _space.Text = _freeBytes is { } free
            ? $"{DownloadItem.FormatBytes(free)} available" + (bytes > free ? " — selected files exceed available space. Choose another drive or fewer files." : "")
            : "Free space unavailable. Check the destination before starting.";
        ButtonStateChanged?.Invoke(this, EventArgs.Empty);
    }
}
