using Rapid.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.App.Services;
using System.Collections.ObjectModel;
using static Rapid.App.Dialogs.FormKit;

namespace Rapid.App.Dialogs;

/// <summary>
/// Rapid's settings: a sidebar of sections, each a page of grouped cards.
///
/// Built in code rather than XAML. The pages share the same three shapes (card, row,
/// stacked row), which a builder says once and markup said two hundred times; and the old
/// markup was the file most likely to trip XamlCompiler's silent failures.
///
/// Everything edits copies until Save, so Cancel really cancels.
/// </summary>
public sealed partial class SettingsDialog : UserControl, ICloseRequestedWindowForm, IWindowFormChrome, IButtonStateWindowForm
{
    public Action? ImportRequested { get; set; }
    public Action? ExportRequested { get; set; }
    public Action? AboutRequested { get; set; }

    /// <summary>
    /// What the main window can ask to open. Several map onto one page now: the pages are
    /// grouped by what someone came to change, not one per subsystem.
    /// </summary>
    public enum Section { General, Connections, Proxy, Browser, CaptureRules, Passwords, System, Advanced, Appearance, Torrents, Shortcuts, Experimental, About }

    private readonly AppSettings _settings;
    private readonly nint _owner;
    private readonly HttpClient _http;
    private readonly string _browserStatus;

    private readonly NavigationView _nav = new() {
        PaneDisplayMode = NavigationViewPaneDisplayMode.Auto, OpenPaneLength = 240, CompactPaneLength = 48,
        CompactModeThresholdWidth = 540, ExpandedModeThresholdWidth = 900,
        IsPaneOpen = true, IsPaneToggleButtonVisible = true, IsSettingsVisible = false,
        IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed, IsTitleBarAutoPaddingEnabled = false
    };
    /// <summary>
    /// The sidebar, in order: each page, its icon, and the sections it holds. Proxy lives
    /// with the network because nobody looks for it anywhere else. Capture rules have their
    /// own page again: stacked under Browser they made it the longest page by far, and the
    /// rules are what people come back to tune.
    /// </summary>
    private static readonly (string Title, Section Icon, Section[] Holds)[] Pages =
    [
        ("Downloads", Section.General, [Section.General]),
        ("Network", Section.Connections, [Section.Connections, Section.Proxy]),
        ("Browser", Section.Browser, [Section.Browser]),
        ("Capture rules", Section.CaptureRules, [Section.CaptureRules]),
        ("Sign-ins", Section.Passwords, [Section.Passwords]),
        // "System" rather than "Windows": beside Downloads and Browser, "Windows" read as
        // the app's own windows.
        ("System", Section.System, [Section.System]),
        ("Components", Section.Advanced, [Section.Advanced]),
        ("Appearance", Section.Appearance, [Section.Appearance]),
        ("Torrents", Section.Torrents, [Section.Torrents]),
        ("Keyboard", Section.Shortcuts, [Section.Shortcuts]),
        ("YouTube & audio", Section.Advanced, []),
        ("arXiv", Section.Advanced, []),
        ("GitHub & Hugging Face", Section.Proxy, []),
        ("Command line & storage", Section.System, []),
        ("Experimental", Section.Experimental, [Section.Experimental]),
        ("About", Section.About, [Section.About]),
    ];

    private readonly FrameworkElement[] _pages = new FrameworkElement[Pages.Length];

    private readonly ObservableCollection<CategoryRule> _categories = [];
    private readonly ObservableCollection<LoginRow> _logins = [];
    private readonly ObservableCollection<string> _extensions = [];

    private string _folder;

    public string PrimaryText => "Save";
    public string? SecondaryText => null;
    public string? CancelText => "Cancel";
    public bool AccentPrimary => true;
    public bool CanPrimary => string.IsNullOrEmpty(_shortcutError.Text);
    public bool CanSecondary => false;
    public Thickness BodyPadding => new(0);
    public UIElement? FooterStart => null;
    public event EventHandler<WindowFormCloseEventArgs>? CloseRequested;

    /// <summary>Set when the user asked for the browser extension walkthrough.</summary>
    public bool RequestedSetup { get; private set; }

    // ═══ General ═══
    private readonly TextBox _folderBox = new() { IsReadOnly = true };
    private readonly ToggleSwitch _sortByType;
    private readonly ToggleSwitch _overwrite;
    private readonly ToggleSwitch _tagClashes;
    private readonly ComboBox _nameFrom = new() { MinWidth = 190 };
    private readonly ToggleSwitch _serverTimestamp;
    private readonly ToggleSwitch _startAuto;
    private readonly ToggleSwitch _progressWindow;
    private readonly ToggleSwitch _completeDialog;
    private readonly ComboBox _doubleClick = new() { MinWidth = 190 };
    private readonly NumberBox _keepDays = Number(0, 3650);
    private readonly SimpleTable<CategoryRule> _categoryTable;
    private Button? _categoryEdit, _categoryDelete;

    // ═══ Connections ═══
    private readonly NumberBox _concurrent = Number(1, 16);
    private readonly NumberBox _connections = Number(1, 32);
    private readonly NumberBox _timeout = Number(5, 300);
    private readonly NumberBox _retries = Number(0, 20);
    private readonly NumberBox _speedLimit = Number(0, 10_000_000);
    private readonly ToggleSwitch _gentle;
    private readonly ToggleSwitch _windowsAuth;
    private readonly ToggleSwitch _autoRetry;
    private readonly TextBox _hostLimits = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 72, PlaceholderText = "example.com = 1" };

    // ═══ Proxy ═══
    private readonly ComboBox _proxyMode = new() { MinWidth = 220 };
    private readonly ComboBox _proxyProtocol = new() { MinWidth = 220 };
    private readonly TextBox _proxyHost = new() { Header = "Host" };
    private readonly NumberBox _proxyPort = new() { Header = "Port", Minimum = 1, Maximum = 65535, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
    private readonly TextBox _proxyUser = new() { Header = "User name" };
    private readonly PasswordBox _proxyPassword = new() { Header = "Password" };

    // ═══ Browser ═══
    private readonly ToggleSwitch _monitoring;
    private readonly ToggleSwitch _confirmCaptures;
    private readonly ToggleSwitch _notifyMedia;
    private readonly ToggleSwitch _clipboard;
    private readonly NumberBox _port = Number(1024, 65535);
    private readonly ListView _extensionList = new() { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 120 };
    private readonly Button _revoke;

    // ═══ Capture rules ═══
    private readonly TextBox _captureTypes = Multiline(64);
    private readonly TextBox _videoTypes = Multiline(48);
    private readonly TextBox _mediaTypes = Multiline(48);
    private readonly TextBox _skipHosts = Multiline(48);
    private readonly TextBox _alwaysHosts = Multiline(48);
    private readonly NumberBox _minVideo = Number(0, 1_048_576);

    // ═══ Passwords ═══
    private readonly SimpleTable<LoginRow> _loginTable;
    private Button? _loginEdit, _loginDelete;

    // ═══ System ═══
    private readonly ToggleSwitch _trayIcon;
    private readonly ToggleSwitch _backgroundDownloads;
    private readonly ToggleSwitch _minimizeToTray;
    private readonly ToggleSwitch _closeToTray;
    private readonly ToggleSwitch _startMinimized;
    private readonly ToggleSwitch _startWithWindows;
    private readonly ToggleSwitch _resumeOnStartup;
    private readonly ToggleSwitch _preventSleep;
    private readonly ToggleSwitch _shutdown;
    private readonly TextBox _runWhenDone = new() { PlaceholderText = "Nothing" };
    private readonly ToggleSwitch _scan;
    private readonly TextBox _antivirusPath = new() { PlaceholderText = "Path to the scanner" };
    private readonly TextBox _antivirusArgs = new() { PlaceholderText = "Command line parameters" };

    // ═══ Advanced ═══
    private readonly TextBlock _ffmpegStatus = Status();
    private readonly TextBlock _ytDlpStatus = Status();
    private readonly Button _ffmpegInstall = new() { MinWidth = 84 };
    private readonly Button _ytDlpInstall = new() { MinWidth = 84 };
    private readonly Button _ffmpegWinget = new() { Content = "winget", MinWidth = 68 };
    private readonly Button _ytDlpWinget = new() { Content = "winget", MinWidth = 68 };
    private readonly TextBlock _componentSource = Hint("");
    private readonly TextBox _userAgent = new();
    private readonly ToggleSwitch _checkUpdates;
    private readonly TextBlock _updateStatus = Status();
    private readonly Button _checkNow = new() { Content = "Check now", MinWidth = 84 };
    private readonly TextBlock _diagnosticsStatus = Status();
    private string? _updatePage;

    public SettingsDialog(AppSettings settings, nint owner, HttpClient http, string browserStatus = "")
    {
        _settings = settings;
        _owner = owner;
        _http = http;
        _browserStatus = browserStatus;
        _folder = settings.ResolvedDownloadFolder;

        _sortByType = Toggle(settings.SortByType);
        _overwrite = Toggle(settings.OverwriteExisting);
        _tagClashes = Toggle(settings.TagClashingNames);
        _serverTimestamp = Toggle(settings.UseServerTimestamp);
        _startAuto = Toggle(settings.StartAutomatically);
        _progressWindow = Toggle(settings.ShowProgressWindow);
        _completeDialog = Toggle(settings.ShowCompleteDialog);
        _gentle = Toggle(settings.AdaptiveConnections);
        _windowsAuth = Toggle(settings.UseWindowsCredentials);
        _autoRetry = Toggle(settings.AutoRetry);
        _resumeOnStartup = Toggle(settings.ResumeOnStartup);
        _monitoring = Toggle(settings.BrowserMonitoring);
        _confirmCaptures = Toggle(settings.ConfirmCaptures);
        _notifyMedia = Toggle(settings.NotifyOnMedia);
        _clipboard = Toggle(settings.MonitorClipboard);
        _trayIcon = Toggle(settings.ShowTrayIcon);
        _backgroundDownloads = Toggle(settings.BackgroundDownloads);
        _minimizeToTray = Toggle(settings.MinimizeToTray);
        _closeToTray = Toggle(settings.CloseToTray);
        _startMinimized = Toggle(settings.StartMinimized);
        // Read from the registry, not from settings: it may have been removed elsewhere.
        _startWithWindows = Toggle(StartupRegistration.IsEnabled);
        _preventSleep = Toggle(settings.PreventSleep);
        _shutdown = Toggle(settings.ShutdownWhenDone);
        _scan = Toggle(settings.ScanWithAntivirus);
        _checkUpdates = Toggle(settings.CheckForUpdates);
        _revoke = PushButton("Revoke", (_, _) =>
        {
            if (_extensionList.SelectedItem is string origin)
                _extensions.Remove(origin);
        });

        // Clones, so Cancel really cancels: the live table is only replaced in Apply.
        foreach (var rule in settings.Categories)
            _categories.Add(rule.Clone());

        foreach (var saved in SiteCredentials.All())
            _logins.Add(new LoginRow { Host = saved.Host, Username = saved.Username, Password = saved.Password });

        foreach (var origin in Pairing.Approved)
            _extensions.Add(origin);

        _categoryTable = new SimpleTable<CategoryRule>(
            ["Category", "File types", "Folder"],
            [new GridLength(96), new GridLength(1, GridUnitType.Star), new GridLength(210)],
            rule => [rule.Name, rule.ExtensionsText, rule.FolderText]);

        _loginTable = new SimpleTable<LoginRow>(
            ["Website or server", "User name"],
            [new GridLength(1, GridUnitType.Star), new GridLength(170)],
            row => [row.Host, row.Username]);

        var groups = new Dictionary<string, List<UIElement>>();
        List<UIElement>? group = null;
        foreach (var element in BuildFeatureOptions()) {
            if (element is TextBlock { Tag: "SettingsGroup" } heading) groups[heading.Text] = group = [];
            if (group is not null) group.Add(element);
        }
        IEnumerable<UIElement> Feature(string name) => groups[name];
        _pages[0] = Page(Pages[0].Title, BuildConnections(speedOnly: true).Concat(Feature("Download redistribution")).Concat(BuildGeneral()));
        _pages[1] = Page(Pages[1].Title, BuildConnections(reliabilityOnly: true).Concat(BuildProxy()));
        _pages[2] = Page(Pages[2].Title, BuildBrowser());
        _pages[3] = Page(Pages[3].Title, BuildCaptureRules());
        _pages[4] = Page(Pages[4].Title, BuildPasswords());
        _pages[5] = Page(Pages[5].Title, BuildSystem().Concat(Feature("Completion and taskbar")));
        _pages[6] = Page(Pages[6].Title, BuildAdvanced().Concat(Feature("Runtime location and maintenance")));

        _pages[7] = Page("Appearance", BuildAppearance());
        _pages[8] = Page("Torrents", BuildTorrents());
        _pages[9] = Page("Keyboard", BuildShortcuts());
        _pages[10] = Page(Pages[10].Title, Feature("YouTube and site video"));
        _pages[11] = Page(Pages[11].Title, Feature("arXiv"));
        _pages[12] = Page(Pages[12].Title, Feature("Opt-in download mirrors"));
        _pages[13] = Page(Pages[13].Title, Feature("Command line and storage"));
        _pages[14] = Page("Experimental", BuildExperimental());
        _pages[15] = Page("About", BuildAbout());
        Content = BuildShell();
        _nav.SelectedItem = _nav.MenuItems[0];
    }

    public void SelectSection(Section section) =>
        _nav.SelectedItem = _nav.MenuItems[Math.Max(0, Array.FindIndex(Pages, p => p.Holds.Contains(section)))];

    /// <summary>A heading partway down a page, where two old sections now share it.</summary>
    private static TextBlock PartTitle(string text) => new()
    {
        Text = text,
        FontSize = 16,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Margin = new Thickness(2, 26, 0, 0),
    };

    // ═══════════════════════════════════════
    // ═══ Shell
    // ═══════════════════════════════════════

    private static FrameworkElement IntegerSlider(NumberBox value, int minimum, int maximum)
    {
        var slider = new Slider { Minimum = minimum, Maximum = maximum, StepFrequency = 1, Value = value.Value, Width = 220 };
        var label = new TextBlock { Text = value.Value.ToString("0"), Width = 28, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, e) => { value.Value = Math.Round(e.NewValue); label.Text = value.Value.ToString("0"); };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { label, slider } };
    }
    private Grid BuildShell()
    {
        var content = new Grid();
        foreach (var page in _pages) content.Children.Add(page);
        for (var index = 0; index < Pages.Length; index++) {
            var (title, _, _) = Pages[index];
            var image = SettingsNavigationIcons.Create(title);
            var item = new NavigationViewItem { Content = title, Icon = image, Tag = index };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, title);
            ToolTipService.SetToolTip(item, title); _nav.MenuItems.Add(item);
        }
        // A single underlying window material, not a separate sidebar tint.
        var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _nav.Background = clear;
        foreach (var key in new[] { "NavigationViewDefaultPaneBackground", "NavigationViewExpandedPaneBackground", "NavigationViewContentBackground", "NavigationViewTopPaneBackground", "NavigationViewContentGridBorderBrush" })
            _nav.Resources[key] = clear;
        _nav.Content = content;
        _nav.SelectionChanged += (_, args) => {
            if (args.SelectedItem is not NavigationViewItem { Tag: int selected }) return;
            for (var i = 0; i < _pages.Length; i++) _pages[i].Visibility = i == selected ? Visibility.Visible : Visibility.Collapsed;
        };
        var shell = new Grid(); shell.Children.Add(_nav); return shell;
    }
    private static Grid Page(string title, IEnumerable<UIElement> blocks)
    {
        var stack = new StackPanel { Spacing = 8, Padding = new Thickness(12, 0, 12, 16), HorizontalAlignment = HorizontalAlignment.Stretch };
        StackPanel? section = null;
        foreach (var block in blocks) {
            if (block is TextBlock { Tag: "SettingsGroup" } heading) {
                section = new StackPanel { Spacing = 6 };
                stack.Children.Add(new Expander { Header = heading.Text, Content = section, IsExpanded = true,
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });
            } else if (section is not null) section.Children.Add(block);
            else stack.Children.Add(block);
        }
        var root = new Grid { RowSpacing = 10 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var headingText = new TextBlock { Text = title, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0) };
        var pageHeading = IconCaption("page:" + title, headingText); pageHeading.Margin = new Thickness(16, 14, 16, 4);
        root.Children.Add(pageHeading);
        var scroll = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Disabled };
        Grid.SetRow(scroll, 1); root.Children.Add(scroll); root.Visibility = Visibility.Collapsed;
        return root;
    }

    // ═══════════════════════════════════════
    // ═══ Tables
    // ═══════════════════════════════════════

    private void ShowCategories() => _categoryTable.Show(_categories, "No categories. Everything is filed under Other.");

    private void ShowLogins() => _loginTable.Show(_logins, "No saved logins yet. Add one here, or tick \"Remember this login\" when a download asks for one.");

    private async Task AddCategoryAsync()
    {
        var rule = new CategoryRule { Name = "New category" };
        if (await EditCategoryAsync(rule, isNew: true))
            _categories.Add(rule);
        ShowCategories();
        _categoryTable.Select(_categories.Contains(rule) ? rule : null);
    }

    private async Task<bool> EditCategoryAsync(CategoryRule rule, bool isNew = false)
    {
        var form = new CategoryEditorForm(rule, _owner);
        var window = new UtilityWindow(form, form, isNew ? "New category" : $"Edit {rule.Name}", 400, 230);
        if (await window.ShowAsync() != ContentDialogResult.Primary)
            return false;

        form.ApplyTo(rule);
        if (!isNew) ShowCategories();
        return true;
    }

    private async Task EditLoginAsync(LoginRow row, bool isNew)
    {
        var form = new LoginEditorForm(row);
        var window = new UtilityWindow(form, form, isNew ? "New login" : "Edit login", 400, 170);
        if (await window.ShowAsync() != ContentDialogResult.Primary)
            return;

        form.ApplyTo(row);
        if (isNew) _logins.Add(row);
        ShowLogins();
        _loginTable.Select(row);
    }

    // ═══════════════════════════════════════
    // ═══ Apply
    // ═══════════════════════════════════════

    /// <summary>Writes the dialog back into settings. Call only on Save.</summary>
    public async Task ApplyAsync()
    {
        var shortcutValues = _shortcutEditors.ToDictionary(pair => pair.Key, pair => pair.Value.Text.Trim());
        if (!KeyboardShortcuts.Validate(shortcutValues, out var shortcutError)) throw new IOException(shortcutError);
        // Permission changes commit together, before the other settings are modified.
        // A storage failure leaves the dialog's whole revocation batch unapplied.
        Pairing.ForgetMany(Pairing.Approved.Where(o => !_extensions.Contains(o)).ToArray());
        _settings.Shortcuts = shortcutValues;
        _settings.DownloadFolder = _folder;
        _settings.SortByType = _sortByType.IsOn;
        _settings.OverwriteExisting = _overwrite.IsOn;
        _settings.TagClashingNames = _tagClashes.IsOn;
        _settings.NameFrom = (NameSource)Math.Max(0, _nameFrom.SelectedIndex);
        _settings.UseServerTimestamp = _serverTimestamp.IsOn;
        _settings.StartAutomatically = _startAuto.IsOn;
        _settings.ShowProgressWindow = _progressWindow.IsOn;
        _settings.ShowCompleteDialog = _completeDialog.IsOn;
        _settings.DoubleClick = (DoubleClickAction)Math.Max(0, _doubleClick.SelectedIndex);
        _settings.KeepInCompleteDays = IntOf(_keepDays, _settings.KeepInCompleteDays);

        // A nameless row would be a category nothing could ever be filed under.
        _settings.Categories = [.. _categories.Where(c => c.Name.Trim().Length > 0)];

        // A row with no host could never be matched against a download.
        SiteCredentials.Replace(_logins
            .Where(l => l.Host.Trim().Length > 0)
            .Select(l => new SiteCredentials.Saved(l.Host.Trim(), l.Username.Trim(), l.Password)));

        _settings.MaxConcurrentDownloads = IntOf(_concurrent, _settings.MaxConcurrentDownloads);
        _settings.DefaultConnections = IntOf(_connections, _settings.DefaultConnections);
        _settings.ConnectionTimeoutSeconds = IntOf(_timeout, _settings.ConnectionTimeoutSeconds);
        _settings.MaxRetriesPerSegment = IntOf(_retries, _settings.MaxRetriesPerSegment);
        _settings.SpeedLimitBytesPerSecond = double.IsNaN(_speedLimit.Value) ? 0 : (long)Math.Round(Math.Max(0, _speedLimit.Value) * 1024);
        _settings.AdaptiveConnections = _gentle.IsOn;
        _settings.UseWindowsCredentials = _windowsAuth.IsOn;
        _settings.AutoRetry = _autoRetry.IsOn;
        _settings.HostConnectionLimits = ParseHostLimits(_hostLimits.Text);

        _settings.ProxyMode = (ProxyMode)Math.Max(0, _proxyMode.SelectedIndex);
        _settings.ProxyProtocol = (ProxyProtocol)Math.Max(0, _proxyProtocol.SelectedIndex);
        _settings.ProxyHost = _proxyHost.Text.Trim();
        _settings.ProxyPort = IntOf(_proxyPort, 0);
        _settings.ProxyUsername = _proxyUser.Text.Trim();
        _settings.ProxyPassword = _proxyPassword.Password;

        _settings.BrowserMonitoring = _monitoring.IsOn;
        _settings.ConfirmCaptures = _confirmCaptures.IsOn;
        _settings.NotifyOnMedia = _notifyMedia.IsOn;
        _settings.MonitorClipboard = _clipboard.IsOn;
        _settings.HandoffPort = IntOf(_port, _settings.HandoffPort);

        _settings.CaptureTypes = Split(_captureTypes.Text);
        _settings.VideoTypes = Split(_videoTypes.Text);
        _settings.MediaTypes = Split(_mediaTypes.Text);
        _settings.MinVideoSizeKb = IntOf(_minVideo, 0);
        _settings.SkipHosts = Split(_skipHosts.Text);
        _settings.AlwaysHosts = Split(_alwaysHosts.Text);

        _settings.ShowTrayIcon = _trayIcon.IsOn;
        _settings.BackgroundDownloads = _backgroundDownloads.IsOn;
        _settings.MinimizeToTray = _minimizeToTray.IsOn;
        _settings.CloseToTray = _closeToTray.IsOn;
        _settings.StartMinimized = _startMinimized.IsOn;
        // Switching it off here is a deliberate answer, so the launch question stops asking.
        if (_settings.StartWithWindows && !_startWithWindows.IsOn)
            _settings.NeverAskAboutStartup = true;
        _settings.StartWithWindows = _startWithWindows.IsOn;
        await StartupRegistration.ApplyAsync(_settings.StartWithWindows);
        _settings.StartWithWindows = StartupRegistration.IsEnabled;
        _settings.ResumeOnStartup = _resumeOnStartup.IsOn;
        _settings.PreventSleep = _preventSleep.IsOn;
        _settings.ShutdownWhenDone = _shutdown.IsOn;
        _settings.RunWhenDone = _runWhenDone.Text.Trim();
        _settings.ScanWithAntivirus = _scan.IsOn;
        _settings.AntivirusPath = _antivirusPath.Text.Trim();
        _settings.AntivirusArguments = _antivirusArgs.Text.Trim();

        _settings.UserAgent = _userAgent.Text.Trim();
        _settings.CheckForUpdates = _checkUpdates.IsOn;

        _settings.AppearanceTheme = _appearanceTheme.SelectedItem as string ?? "Dark";
        _settings.BackdropMode = _backdropMode.SelectedItem as string ?? "MicaAlt";
        SaveTableCustomization();
        _settings.RowDensity = _density.SelectedItem as string ?? "Comfortable";
        _settings.ProgressTintOpacity = _progressOpacity.Value / 100;
        _settings.AcrylicTintOpacity = _acrylicTint.Value / 100;
        _settings.AcrylicLuminosityOpacity = _acrylicLuminosity.Value / 100;
        _settings.RememberWindowSize = _rememberSize.IsOn;
        _settings.TorrentDefaultOrder = (TorrentOrder)Math.Max(0, _torrentOrder.SelectedIndex);
        _settings.TorrentDht = _torrentDht.IsOn;
        _settings.TorrentMaxConnections = (int)(double.IsFinite(_torrentConnections.Value) ? _torrentConnections.Value : 60);
        _settings.TorrentDownloadLimit = (int)(double.IsFinite(_torrentDown.Value) ? _torrentDown.Value * 1024 : 0);
        _settings.TorrentUploadLimit = (int)(double.IsFinite(_torrentUp.Value) ? _torrentUp.Value * 1024 : 524288);
        foreach (var save in _featureSavers) save();
        _settings.Save();
    }

    // ═══════════════════════════════════════
    // ═══ Behaviour
    // ═══════════════════════════════════════

    /// <summary>The manual fields only mean anything for a manual proxy.</summary>
    private void UpdateProxyFields()
    {
        var manual = _proxyMode.SelectedIndex == (int)ProxyMode.Manual;
        _proxyProtocol.IsEnabled = manual;
        _proxyHost.IsEnabled = manual;
        _proxyPort.IsEnabled = manual;
        _proxyUser.IsEnabled = manual;
        _proxyPassword.IsEnabled = manual;
    }

    /// <summary>Hiding the window only makes sense with an icon to get it back from.</summary>
    private void UpdateTrayOptions()
    {
        _minimizeToTray.IsEnabled = _trayIcon.IsOn;
        _closeToTray.IsEnabled = _trayIcon.IsOn;
        _startMinimized.IsEnabled = _trayIcon.IsOn;
        _backgroundDownloads.IsEnabled = _trayIcon.IsOn;
    }

    private void UpdateScanFields()
    {
        _antivirusPath.IsEnabled = _scan.IsOn;
        _antivirusArgs.IsEnabled = _scan.IsOn;
    }

    private int _componentRefreshVersion;

    private async void RefreshComponents()
    {
        var version = ++_componentRefreshVersion;
        _ffmpegStatus.Text = _ytDlpStatus.Text = "Checking…";
        _ffmpegInstall.IsEnabled = _ytDlpInstall.IsEnabled = false;
        _ffmpegWinget.Visibility = _ytDlpWinget.Visibility = Visibility.Collapsed;
        try
        {
            var state = await Task.Run(() =>
            {
                var ffLocal = ToolBox.Local(Tool.Ffmpeg) is not null;
                var ytLocal = ToolBox.Local(Tool.YtDlp) is not null;
                return (ffLocal, ytLocal,
                    ffAvailable: ffLocal || ToolBox.IsAvailable(Tool.Ffmpeg),
                    ytAvailable: ytLocal || ToolBox.IsAvailable(Tool.YtDlp),
                    Winget: ToolBox.HasWinget());
            });
            if (version != _componentRefreshVersion) return;
            _ffmpegStatus.Text = state.ffLocal ? "Installed by Rapid" : state.ffAvailable ? "Found on your PATH" : "Not installed";
            _ytDlpStatus.Text = state.ytLocal ? "Installed by Rapid" : state.ytAvailable ? "Found on your PATH" : "Not installed";
            SetInstallButton(_ffmpegInstall, state.ffLocal, state.ffAvailable, "Reinstall");
            SetInstallButton(_ytDlpInstall, state.ytLocal, state.ytAvailable, "Update");
            _ffmpegWinget.Visibility = _ytDlpWinget.Visibility = state.Winget ? Visibility.Visible : Visibility.Collapsed;
            _componentSource.Text = state.Winget
                ? "winget installs for the whole machine and keeps it updated. Install keeps a private copy in Rapid's folder instead."
                : $"Downloaded from {ToolBox.SourceUrl(Tool.Ffmpeg)} and {ToolBox.SourceUrl(Tool.YtDlp)}.";
        }
        catch (Exception exception)
        {
            App.Log($"Component detection failed: {exception.Message}");
            if (version != _componentRefreshVersion) return;
            _ffmpegStatus.Text = _ytDlpStatus.Text = "Could not check components";
            _ffmpegInstall.IsEnabled = _ytDlpInstall.IsEnabled = true;
        }
    }

    private async Task WingetAsync(Tool tool, Button button, TextBlock status)
    {
        button.IsEnabled = false;
        status.Text = $"Asking winget for {ToolBox.WingetId(tool)}…";

        try
        {
            var (ok, message) = await ToolBox.InstallWithWingetAsync(tool);
            status.Text = ok ? message : $"winget: {message}";
        }
        catch (Exception exception)
        {
            App.Log($"winget install failed: {exception}");
            status.Text = exception.Message;
        }
        finally
        {
            button.IsEnabled = true;

            // Deliberately not RefreshComponents: a fresh install is often not on this
            // process's PATH yet, and "Not installed" would read as a failure.
            await UpdateInstallButtonsAsync();
        }
    }

    /// <summary>
    /// Install is only an offer where there is nothing to use yet. A copy found on PATH is
    /// preferred over Rapid's own, so installing a second one beside it would do nothing;
    /// the button says so instead of inviting the click. yt-dlp is worth re-fetching from
    /// Rapid's own copy because the sites it handles keep changing under it.
    /// </summary>
    private async Task UpdateInstallButtonsAsync()
    {
        var state = await Task.Run(() =>
        {
            var ffLocal = ToolBox.Local(Tool.Ffmpeg) is not null;
            var ytLocal = ToolBox.Local(Tool.YtDlp) is not null;
            return (ffLocal, ytLocal,
                ffAvailable: ffLocal || ToolBox.IsAvailable(Tool.Ffmpeg),
                ytAvailable: ytLocal || ToolBox.IsAvailable(Tool.YtDlp));
        });
        SetInstallButton(_ffmpegInstall, state.ffLocal, state.ffAvailable, "Reinstall");
        SetInstallButton(_ytDlpInstall, state.ytLocal, state.ytAvailable, "Update");
    }

    private static void SetInstallButton(Button button, bool local, bool available, string whenLocal)
    {
        var elsewhere = !local && available;
        button.Content = local ? whenLocal : elsewhere ? "Installed" : "Install";
        button.IsEnabled = !elsewhere;
    }

    private async Task InstallAsync(Tool tool, Button button, TextBlock status)
    {
        button.IsEnabled = false;

        var progress = new Progress<double>(fraction =>
            status.Text = $"Downloading {ToolBox.DisplayName(tool)}… {fraction * 100:F0}%");

        try
        {
            await ToolBox.InstallAsync(tool, _http, progress);
            status.Text = await Task.Run(() => ToolBox.Describe(tool));
        }
        catch (Exception exception)
        {
            App.Log($"Installing {ToolBox.DisplayName(tool)} failed: {exception}");
            status.Text = $"Could not install: {exception.Message}";
        }
        finally
        {
            button.IsEnabled = true;
            RefreshComponents();
        }
    }

    private async void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FolderPicker();
        picker.FileTypeFilter.Add("*");

        // Unpackaged apps have no implicit window for the picker to parent itself to.
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _owner);

        try
        {
            if (await picker.PickSingleFolderAsync() is { } folder)
            {
                _folder = folder.Path;
                _folderBox.Text = _folder;
            }
        }
        catch (Exception exception)
        {
            App.Log($"Folder picker failed: {exception.Message}");
        }
    }

    private async Task<string?> PickProgramAsync()
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add(".bat");
        picker.FileTypeFilter.Add(".cmd");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _owner);

        try
        {
            if (await picker.PickSingleFileAsync() is { } file)
                return file.Path;
        }
        catch (Exception exception)
        {
            App.Log($"File picker failed: {exception.Message}");
        }

        return null;
    }

    private static void Launch(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            App.Log($"Could not open {target}: {exception.Message}");
        }
    }

    // ═══════════════════════════════════════
    // ═══ Small pieces
    // ═══════════════════════════════════════

    private static NumberBox Number(double min, double max) => new()
    {
        Minimum = min,
        Maximum = max,
        Width = 120,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
    };

    private static TextBox Multiline(double height) => new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        Height = height,
    };

    private static TextBlock Status() => new()
    {
        FontSize = 11.5,
        Foreground = Res("RapidAccentBrush"),
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static StackPanel WithResetBelow(TextBox box, Action reset)
    {
        var link = new HyperlinkButton { Content = "Restore defaults", Padding = new Thickness(0), FontSize = 12 };
        link.Click += (_, _) => reset();
        return new StackPanel { Spacing = 6, Children = { box, link } };
    }

    private static int IntOf(NumberBox box, int fallback) =>
        double.IsNaN(box.Value) ? fallback : (int)box.Value;

    /// <summary>
    /// Reads the "host = count" lines. A line not in that shape is dropped rather than
    /// guessed at: a mistyped limit that silently became something else would be worse than
    /// one that plainly did not take.
    /// </summary>
    private static Dictionary<string, int> ParseHostLimits(string text)
    {
        var limits = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in text.ReplaceLineEndings()
                                 .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('=', 2);
            if (parts.Length != 2)
                continue;

            var host = parts[0].Trim();
            if (host.Length == 0 || !int.TryParse(parts[1].Trim(), out var count))
                continue;

            limits[host] = Math.Clamp(count, 1, Rapid.Core.SegmentedDownloader.MaxConnections);
        }

        return limits;
    }

    private static string Join(IEnumerable<string> values) => string.Join(", ", values);

    /// <summary>Accepts commas, spaces or newlines, and tolerates a leading dot on a type.</summary>
    private static List<string> Split(string text) =>
    [
        .. text.Split([',', ' ', '\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
               .Select(part => part.Trim().TrimStart('.').ToLowerInvariant())
               .Where(part => part.Length > 0)
               .Distinct()
    ];
}
