"""Portable structural checks; not a substitute for the Windows XAML compiler."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
for p in root.rglob('*.xaml'):
    tree = ET.parse(p)
    for element in tree.iter():
        children = list(element)
        content = [i for i, child in enumerate(children) if '.' not in child.tag.split('}')[-1]]
        properties = [i for i, child in enumerate(children) if '.' in child.tag.split('}')[-1]]
        if content:
            assert not any(content[0] < i < content[-1] for i in properties), f'XAML property element between content entries: {p}: {element.tag}'
print('PASS: XAML property elements are not interleaved with collection content')
for p in root.rglob('*.csproj'): ET.parse(p)
xaml = (root / 'Rapid.App/MainWindow.xaml').read_text()
assert 'x:Name="CategoryFilter"' in xaml and 'x:Name="SelectorBar3"' not in xaml
assert 'IsPaneVisible="False"' in xaml
assert '<Ellipse' not in xaml
assert '<local:RowProgressFill' in xaml
assert 'Text="Name"' in xaml and 'Text="Size"' in xaml
assert 'Click="AppearanceSettings_Click"' in xaml
assert 'ChipPanel' not in xaml
print('PASS: XML, category dropdown, single-view chrome, row fill, table headers, no status ellipses')

styles = root / 'Rapid.App/Themes'
assert (styles / 'DesignSystem.xaml').exists()
assert 'TemplateBinding Foreground' in (styles / 'Generic.xaml').read_text()
assert 'Mode=OneWay' in xaml
assert 'BasedOn=' in (styles / 'DesignSystem.xaml').read_text()
assert 'DensityStyles/Compact.xaml' not in (root / 'Rapid.App/Assets/Density.xaml').read_text()
assert 'SystemAccentColorLight2' not in (root / 'Rapid.App/App.xaml').read_text()
print('PASS: shared styles, templated fill, one-way binding, standard density, system accent')

assert 'ShellFileIcon FileName="{Binding Name, Mode=OneWay}"' in xaml
shell = (root / 'Rapid.App/Services/ShellFileIcons.cs').read_text()
assert 'useAttributes = 0x10' in shell
assert 'DestroyIcon(icon)' in shell and 'DeleteObject(bitmap)' in shell
print('PASS: shell file-type icons, live filename binding and native handle cleanup')

app = (root / 'Rapid.App/App.xaml.cs').read_text()
program = (root / 'Rapid.App/Program.cs').read_text()
tray = (root / 'Rapid.App/Interop/TrayIcon.cs').read_text()
assert app.index('_window.Activate();') < app.index('_ = InitializeOptionalServicesAsync();')
assert 'ShowStartupFailure(exception)' in app
assert 'RequestShowWindow' in program and 'show.Set()' in program
assert 'RegisterWindowMessage("TaskbarCreated")' in tray
assert 'SetStartsSuspended' in (root / 'Rapid.Core/Services/DownloadService.cs').read_text()
assert (root / 'Recover-Rapid.ps1').exists()
print('PASS: startup ordering, visible failures, second-instance restore signal, tray recovery and background gate source checks')

# Regression: a nonexistent accent Color key prevented InitializeComponent from
# loading the main window. Keep theme-specific OS palette colors, not brush keys.
design = ET.parse(styles / 'DesignSystem.xaml').getroot()
ns = {'xaml': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
key = '{http://schemas.microsoft.com/winfx/2006/xaml}Key'
themes = design.find('xaml:ResourceDictionary.ThemeDictionaries', ns)
assert themes is not None
expected = {'Default': 'SystemAccentColorLight3', 'Light': 'SystemAccentColorDark2',
            'HighContrast': 'SystemColorHighlightColor'}
for theme in themes:
    if theme.get(key) in expected:
        brush = next(b for b in theme if b.get(key) == 'RapidAccentBrush')
        assert brush.get('Color') == '{ThemeResource ' + expected.pop(theme.get(key)) + '}'
assert not expected
for p in (root / 'Rapid.App').rglob('*.xaml'):
    assert '{ThemeResource AccentTextFillColorPrimary}' not in p.read_text(), p
print('PASS: accent resource startup regression; light, dark and high-contrast OS colors')

# Compact shell and empty-state regression.
assert 'x:Name="ViewSummaryText"' not in xaml
assert 'x:Name="DetailsPane"' not in xaml and 'x:Name="DetailsToggle"' not in xaml
assert 'OverflowButtonVisibility="Collapsed"' in xaml
assert 'x:Name="DownloadList" Grid.Row="2"' in xaml
assert 'x:Name="EmptyState" Grid.Row="2"' in xaml
assert '<ListView.Header>' not in xaml
main = (root / 'Rapid.App/MainWindow.xaml.cs').read_text()
assert 'EmptyState.Visibility = _visible.Count == 0' in main
assert '_settings.RememberWindowSize ? Math.Clamp(_settings.WindowWidth, 780, 2400) : 900' in main
assert 'await ShowInWindowAsync(new PropertiesDialog(item, downloads: _downloads)' in (root / 'Rapid.App/MainWindow.Actions.cs').read_text()
print('PASS: compact shell, separate header, count-driven empty state, no details sidebar or overflow menu')

assert 'Complete="{Binding IsComplete, Mode=OneWay}"' in xaml
assert 'Snapshot="{Binding Torrent, Mode=OneWay}"' in xaml
assert 'CornerRadius="0"' not in xaml
assert 'private readonly ComboBox _torrentOrder' in (root / 'Rapid.App/Dialogs/SettingsDialog.Design.cs').read_text()
assert 'Tab("Pieces"' in (root / 'Rapid.App/Dialogs/TorrentInspectorTabs.cs').read_text()
assert 'private readonly NavigationView _nav' in (root / 'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
print('PASS: actual torrent map binding, completion hiding, standard radii, icon inspector and settings sidebar')

assert 'x:Name="ViewTitleText"' not in xaml
assert 'Glyph="&#xE710;"' in xaml
assert 'AllowDrop="True" DragOver="Torrent_DragOver" Drop="Torrent_Drop"' in xaml
assert 'Style="{StaticResource RapidRowProgressFillStyle}"' in xaml
assert 'Themes/Generic.xaml' in (root / 'Rapid.App/App.xaml').read_text()
assert 'x:Key="RapidRowProgressFillStyle"' in (styles / 'Generic.xaml').read_text()
assert 'MinWidth="180" Margin="6,0,6,0"' in xaml
assert 'SetFilePriorityAsync' in (root / 'Rapid.Core/Services/NativeTorrentSession.cs').read_text()
assert 'TorrentFiles = entry.TorrentFiles' in (root / 'Rapid.Core/Services/DownloadService.cs').read_text()
print('PASS: single toolbar, wide stretch search, explicit progress style, drop confirmation and persisted file selection')

assert '<KeyboardAccelerator ' not in xaml
assert 'Ctrl+' not in xaml and '(Esc)' not in xaml
assert 'RootGrid.PreviewKeyDown += Shortcut_KeyDown' in main
assert 'IButtonStateWindowForm' in (root / 'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
assert '<Version>1.6.9</Version>' in (root / 'Rapid.App/Rapid.App.csproj').read_text()
assert 'Current.Revision' in (root / 'Rapid.App/Services/Updates.cs').read_text()
assert 'RapidAcrylicBackdrop' in (root / 'Rapid.App/MainWindow.Design.cs').read_text()
print('PASS: version revision, no main UI key hints, configurable shortcut router and native Acrylic controller')

assert 'Text="Speed"' in xaml and 'Text="Status / Speed"' not in xaml
assert 'Click="RowAction_Click"' not in xaml
assert 'Height="{ThemeResource RapidRowHeight}"' in xaml
assert 'SearchToggle_Click' in xaml and 'PasteMagnet_Click' in xaml
inspector = (root / 'Rapid.App/Dialogs/TorrentInspectorTabs.cs').read_text()
assert 'if (item.IsTorrent) Tab("Pieces"' in inspector and 'map.ActualWidth' in inspector
assert 'VideoOptionsForm' in (root / 'Rapid.App/MainWindow.Media.cs').read_text()
print('PASS: compact rows, speed-only column, toolbar pause, responsive search, magnet menu, torrent-only map and video options')

assert 'Text="Progress"' not in xaml and 'Text="Date"' in xaml
assert 'TableRow_DataContextChanged' in xaml
columns = (root / 'Rapid.App/MainWindow.Columns.cs').read_text()
assert 'TableAppearance.Normalize' in columns and 'ColumnConverter' in columns
assert '"Compressed" => new(30, 0, 20)' in (root / 'Rapid.Core/Models/TableAppearance.cs').read_text()
graph = (root / 'Rapid.App/Dialogs/TransferGraph.cs').read_text()
assert 'PointerMoved' in graph and 'Last 15 minutes' in graph and 'CSV' in graph
assert 'Physical disk reads' in graph and 'not instrumented' in graph
print('PASS: date replaces progress, compressed density, configurable columns and honest time-filtered history')

layout = (root / 'Rapid.App/MainWindow.Layout.cs').read_text()
assert 'TableStripes.OverlayAlpha(index, _settings.StripeOpacity)' in layout
assert 'shade.A = highContrast ? (byte)0 : alpha' in layout
assert 'CornerRadius="{ThemeResource RapidControlRadius}" x:Name="SearchToggle"' in xaml
assert 'CornerRadius="{ThemeResource RapidControlRadius}" x:Name="SearchClose"' in xaml
assert 'ActualThemeChanged="TransferRow_ActualThemeChanged"' in xaml
print('PASS: neutral theme-based row striping and rounded Search/Close Search buttons')

selection = (root / 'Rapid.App/MainWindow.Selection.cs').read_text()
assert 'SelectionMarquee' in xaml and 'IsHitTestVisible="False" Canvas.ZIndex="10"' in xaml
assert 'CapturePointer(e.Pointer)' in selection and 'ReleasePointerCapture(e.Pointer)' in selection
assert '_dragStartScroll' in selection and 'scroll.ChangeView' in selection
assert 'CancelDragSelection' in selection and '_suppressRightMenuUntil' in selection
assert 'Show hidden downloads' in xaml and 'Hide from list' in xaml
assert 'items = items.Where(i => !i.IsHidden)' in main
assert 'IsHidden = entry.IsHidden' in (root / 'Rapid.Core/Services/DownloadService.cs').read_text()
assert 'IsHidden = i.IsHidden' in (root / 'Rapid.Core/Services/DownloadStore.cs').read_text()
print('PASS: right-drag overlay/capture/cancellation, auto-scroll, hidden recovery and persistent visibility flags')

acrylic = (root / 'Rapid.App/Services/RapidAcrylicBackdrop.cs').read_text()
mica = (root / 'Rapid.App/Services/RapidMicaBackdrop.cs').read_text()
for controller in (acrylic, mica):
    assert 'configuration.Theme = theme == ElementTheme.Light' in controller
    assert 'FallbackColor' in controller and 'configuration.IsHighContrast' in controller
    assert 'IsInputActive = true' not in controller
assert '<AutoSuggestBox.Resources>' in xaml
assert 'x:Key="TextControlBackgroundFocused" Color="Transparent"' in xaml
assert 'x:Key="TextControlBackgroundFocused" Color="{ThemeResource SystemColorWindowColor}"' in xaml
print('PASS: explicit Acrylic/Mica theme and fallback, transparent focused search, native activation and high-contrast policy')

row_style = ET.parse(root / 'Rapid.App/MainWindow.xaml')
nsui = '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
for button in row_style.iter(nsui + 'AppBarButton'):
    assert button.attrib.get('Style') == '{StaticResource RapidToolbarButtonStyle}'
toolbar = (root / 'Rapid.App/Themes/ToolbarControls.xaml').read_text()
assert 'ButtonSurface.Background' in toolbar and 'AppBarButtonInnerBorderCompactMargin' not in toolbar
assert 'GroupPadding="0"' in xaml and 'ContainerContentChanging="DownloadList_ContainerContentChanging"' in xaml
assert '<Setter Property="MaxHeight" Value="{ThemeResource RapidRowHeight}"/>' in xaml
assert 'new Viewbox { Stretch = Stretch.Uniform' in (root / 'Rapid.App/ShellFileIcon.cs').read_text()
print('PASS: full-button hover template, density-sized containers/group gaps and uniformly fitted shell icons')

assert 'public static NavigationView Build' in inspector and 'new TabView' not in inspector
assert 'if (selected != "Pieces") return;' in inspector
assert 'lastBins.SequenceEqual(bins)' in inspector and 'map.Children.Clear()' not in inspector
properties = (root / 'Rapid.App/Dialogs/PropertiesDialog.cs').read_text()
assert 'new ShellFileIcon { FileName = item.Name' in properties and 'Visuals.CategoryGlyph(item)' not in properties
assert 'await Task.Run' in properties and 'file.LastWriteTime' in properties
assert 'resize.Stop(); resize.Start();' in graph and 'timer.Stop()' in graph and 'TimeSpan.FromSeconds(1)' in graph
assert '_lastMaintenanceTick >= 10_000' in main and 'OverlappedPresenterState.Minimized' in main
print('PASS: 1.6.9 sidebar inspector, real association icons, async metadata, idle/hidden/resize throttling and reused piece cells')

for name in ('RapidAcrylicBackdrop', 'RapidMicaBackdrop'):
    controller = (root / f'Rapid.App/Services/{name}.cs').read_text()
    assert 'new SystemBackdropConfiguration()' in controller
    assert 'configuration.IsInputActive = source.IsInputActive' in controller
    assert 'source.Theme =' not in controller
assert 'WindowSurface.Apply(RootGrid' in main
assert 'WindowSurface.Apply(root' in (root / 'Rapid.App/Dialogs/WindowAppearance.cs').read_text()
assert '<MicaBackdrop Kind="BaseAlt" />' not in xaml
assert 'Background="{ThemeResource ApplicationPageBackgroundThemeBrush}"' in xaml
print('PASS: independently owned backdrop configuration, activation contrast guard and theme-safe startup surface')

assert '"Dark Acrylic"' in (root / 'Rapid.App/Dialogs/SettingsDialog.Design.cs').read_text()
for path in ('Rapid.App/MainWindow.Design.cs', 'Rapid.App/Dialogs/WindowAppearance.cs'):
    source = (root / path).read_text()
    assert '"Dark Acrylic" ? ElementTheme.Dark' in source and 'Tint = .8f, Luminosity = .65f' in source
assert '_controller.TintColor = color' in mica and '_controller.LuminosityOpacity = .8f' in mica
assert 'FromArgb(255, tone' not in layout
print('PASS: Dark Acrylic in main/utility windows, translucent row stripes and explicit active Mica tint')

features = (root / 'Rapid.App/Dialogs/SettingsDialog.Features.cs').read_text()
assert 'foreach (var element in BuildFeatureOptions())' in (root / 'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
for label in ('Embed metadata', 'Embed chapters', 'Minimum redistributed piece', 'GitHub release acceleration', 'Hugging Face acceleration', 'Notification style', 'Download completion sound', 'Configuration data storage', 'Command line tool'):
    assert label in features
engine = (root / 'Rapid.Core/Services/DownloadService.cs').read_text()
assert 'SiteAcceleration.Candidates(item, _settings)' in engine and 'transportUrl' in engine
assert 'ArxivLinks.TitleFromAtom' in engine and '_settings.ArxivSource' in engine
assert 'request.MinimumRedistributionKiB' in (root / 'Rapid.Core/SegmentedDownloader.cs').read_text()
commands = (root / 'Rapid.App/MainWindow.Commands.cs').read_text()
assert 'new FileSystemWatcher' in commands and 'Remove(item, false)' in commands
assert 'ReadLocalCommandsAsync' not in main.split('_refresh.Tick +=')[1].split('_refresh.Start()')[0]
assert 'PortableStorage.Initialize' in (root / 'Rapid.App/Services/StartupRegistration.cs').read_text()
assert 'MediaPreferences.Arguments' in (root / 'Rapid.Core/YtDlp.cs').read_text()
print('PASS: wired media/arxiv/mirror/runtime options, safe redistribution, watcher-driven local commands and portable startup migration')

settings = (root / 'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
assert 'OpenPaneLength = 240' in settings and 'Content = title, Icon = image' in settings
assert 'new Expander' in settings and 'IntegerSlider' in settings
assert 'Feature("YouTube and site video")' in settings and 'Feature("arXiv")' in settings
plus = xaml.split('x:Name="Commands"')[1].split('x:Name="TableHeader"')[0]
assert 'ShowHiddenToggle' not in plus and 'DownloadMp3_Click' in plus
assert 'ConversionCatalog.ForFile' in (root / 'Rapid.App/MainWindow.Actions.cs').read_text()
assert 'AudioOnlyMp3 = entry.AudioOnlyMp3' in (root / 'Rapid.Core/Services/DownloadService.cs').read_text()
assert 'MediaPreferences.Mp3Arguments' in (root / 'Rapid.Core/YtDlp.cs').read_text()
print('PASS: labeled settings/sidebar/groups, list-only hidden toggle, context icons, typed conversions and persisted YouTube MP3 tasks')

capture = ET.parse(root / 'Rapid.App/Dialogs/NewDownloadDialog.xaml')
for button in capture.iter('{http://schemas.microsoft.com/winfx/2006/xaml/presentation}Button'):
    assert button.attrib.get('CornerRadius') == '4'
capture_text = (root / 'Rapid.App/Dialogs/NewDownloadDialog.xaml').read_text()
assert 'PreviewFileIcon" Width="56" Height="56"' in capture_text
assert 'PreviewFileSummary' in capture_text and 'PreviewTransferInfo' in capture_text
recorder = (root / 'Rapid.App/Dialogs/SettingsDialog.Shortcuts.cs').read_text()
assert 'IsReadOnly = true' in recorder and 'Content = "Record"' in recorder
assert 'PreviewKeyDown += RecordShortcut_KeyDown' in recorder and 'ShortcutChord.TryRecord' in recorder
assert 'e.Key == VirtualKey.Escape' in recorder and 'record.LostFocus' in recorder
print('PASS: rounded capture controls, large Explorer icon/summary and real key-event shortcut recorder')

assert 'Tab("History", "\\uE81C"' in inspector and 'Tab("Activity", "\\uE9D9"' in inspector
assert 'Tab("Network"' in inspector and 'Tab("Integrity"' in inspector and 'Session events' in inspector
panels = (root / 'Rapid.App/Dialogs/TransferInspectorPanels.cs').read_text()
assert 'Checksum.ComputeAsync' in panels and 'panel.Unloaded += (_, _) => { generation++; work?.Cancel(); }' in panels
assert 'TransferDiagnostics.Report(item)' in panels and 'SetItemSpeedLimit' in panels
assert 'BandwidthLimiter = LimiterFor(item)' in engine
assert 'HierarchicalBandwidthLimiter' in (root / 'Rapid.Core/BandwidthLimiter.cs').read_text()
print('PASS: distinct History/Activity icons, inspector limits/integrity/events, redacted export and engine-backed file caps')

labs = (root / 'Rapid.App/Dialogs/SettingsDialog.Labs.cs').read_text()
assert 'BuildExperimental()' in labs and 'Adaptive connection tuning' in labs and '_gentle' in labs
assert 'https://github.com/opngo' in labs and 'By Opngo' in labs
settings = (root / 'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
assert 'SettingsNavigationIcons.Create(title)' in settings
assert settings.index('("Experimental", Section.Experimental') < settings.index('("About", Section.About')
assert 'Tab("Segments"' in inspector and 'HttpSegments' in panels and 'Last snapshot retained' in panels
print('PASS: lab settings, bottom About attribution and real HTTP segment inspector')

explorer = (root / 'Rapid.App/Dialogs/SiteExplorerForm.cs').read_text()
assert 'SiteExplorer.DiscoverAsync' in explorer and 'Task.Run' in explorer and 'Unloaded += (_, _) => _work?.Cancel()' in explorer
assert 'SiteExplorer_Click' in (root / 'Rapid.App/MainWindow.xaml').read_text()
assert 'batch.PrefillLinks(explorer.SelectedUrls)' in (root / 'Rapid.App/MainWindow.Dialogs.cs').read_text()
assert 'video-overlay.js' in (root / 'Rapid.App/Rapid.App.csproj').read_text()
print('PASS: cancellable native Site Explorer with batch review and shared Firefox overlay packaging')

projects_ui = (root / 'Rapid.App/Dialogs/GrabberProjectsForm.cs').read_text()
projects_host = (root / 'Rapid.App/MainWindow.GrabberProjects.cs').read_text()
assert 'GrabberProjects_Click' in (root / 'Rapid.App/MainWindow.xaml').read_text()
assert 'TickAsync(DateTimeOffset.UtcNow)' in projects_host and 'TimeSpan.FromSeconds(15)' in projects_host
assert 'Review scheduled discovery results' in projects_host and 'MarkReviewedAsync' in projects_ui
assert 'CancelActiveAsync' in projects_ui and 'DateTimeOffset.TryParseExact' in projects_ui
assert '_grabberProjectTimer.Stop()' in (root / 'Rapid.App/MainWindow.xaml.cs').read_text()
print('PASS: durable grabber scheduler, explicit-offset editing, review-only downloads and shutdown cancellation')

file_drag = (root / 'Rapid.App/MainWindow.FileDrag.cs').read_text()
assert 'SetDataProvider(StandardDataFormats.StorageItems' in file_drag and 'request.GetDeferral()' in file_drag
assert 'DataPackageOperation.Copy | DataPackageOperation.Move' in file_drag
assert 'File.Delete' not in file_drag and 'File.Move' not in file_drag
assert 'CanDragItems="False"' in xaml and 'CanDrag="True" DragStarting="CompletedRow_DragStarting"' in xaml
assert (root / 'Rapid.App/MainWindow.Design.cs').read_text().count('ContainsKey(FileDragMarker)') == 2
print('PASS: native storage drag provider, copy/move negotiation, no source deletion and self-drop protection')

zip_ui = (root / 'Rapid.App/Dialogs/ZipExplorerForm.cs').read_text()
assert 'ZipExplorer.InspectAsync' in zip_ui and 'ZipExplorer.ExtractAsync' in zip_ui
assert 'Unloaded += (_, _) => work?.Cancel()' in zip_ui and 'ZipExplorer_Click' in (root / 'Rapid.App/MainWindow.xaml').read_text()
assert 'CRC' in zip_ui and 'RemoteZipExplorer.InspectAsync' in zip_ui and 'RemoteZipExplorer.ExtractAsync' in zip_ui
print('PASS: native local/remote ZIP inspection, selected extraction and lifecycle cancellation')

ordering = (root / 'Rapid.Core/DownloadOrdering.cs').read_text()
main = (root / 'Rapid.App/MainWindow.xaml.cs').read_text()
selection = (root / 'Rapid.App/MainWindow.Selection.cs').read_text()
assert 'return DownloadOrdering.Apply(items, _settings.LibrarySort)' in main
assert 'OutsideTable_Pressed' in selection and 'OutsideTable_Released' in selection and 'DispatcherQueuePriority.Low' in selection
assert 'FindAncestor<CommandBar>' in selection and '_searchRefresh.Stop()' in selection
assert 'DownloadOrdering.ToggleColumn' in (root / 'Rapid.App/MainWindow.Columns.cs').read_text()
assert '_visibleRowIndices.TryGetValue' in (root / 'Rapid.App/MainWindow.Layout.cs').read_text()
assert 'ThenBy(i => i.Id' in ordering and '!i.TotalBytes.HasValue' in ordering
print('PASS: real stable sorting, reversible headers, outside-click deselection with deferred toolbar handling, debounced search and indexed striping')

installer = (root / 'installer/rapid.nsi').read_text()
theme = (root / 'installer/dark-theme.nsh').read_text()
assert '!include "dark-theme.nsh"' in installer and 'Call un.DarkPage' in installer and 'Call DarkPage' in installer
assert 'MUI_WELCOMEFINISHPAGE_BITMAP' in theme and 'DwmSetWindowAttribute' in theme
assert 'Repair Rapid' in installer and 'Delete the entire Rapid app-data folder' in installer
assert "'video-overlay.js'" in (root / 'installer/build-packages.ps1').read_text()
print('PASS: dark installer/artwork hooks, maintenance/data-deletion controls and Firefox overlay payload')

visuals = (root / 'Rapid.App/Dialogs/SettingsDialog.TransferVisuals.cs').read_text()
assert 'Progress at 0%' in visuals and 'Selection highlight' in visuals and 'Latest-point diameter' in visuals
assert 'Transfer overview' in graph and 'BezierSegment' in graph and 'PenLineJoin.Round' in graph
assert 'item.IsComplete ? 100' in graph and '_from = now.AddSeconds' in graph
assert 'TransferVisuals.ProgressColor' in (root / 'Rapid.App/RowProgressFill.cs').read_text()
assert 'RapidSelectionBrush' in xaml and 'RapidControlRadius' in xaml
print('PASS: configurable yellow selection, red/green ramp, table-only radius, multi-series history, rounded curves and inset markers')

assert 'SettingsNavigationIcons.Create(title)' in settings and 'private static PathIcon LabIcon()' not in settings
assert 'NavigationViewPaneDisplayMode.Auto' in settings and 'IsPaneToggleButtonVisible = true' in settings
assert 'NavigationViewExpandedPaneBackground' in settings and 'RapidSidebarBrush' not in settings
assert 'IsPaneToggleButtonVisible = true' in inspector and 'NavigationViewPaneDisplayMode.Auto' in inspector
assert 'SetContentFromSoftwareBitmap' in file_drag and 'Path.GetFileName(paths[0])' not in file_drag
assert 'FileDragPolicy.ShouldCopy' in file_drag and 'request.GetDeferral()' in file_drag
print('PASS: vector lab icon, native collapsible matched-material panes, compact drag preview and persisted copy/move modes')

remote_zip = (root / 'Rapid.Core/RemoteZipExplorer.cs').read_text()
assert 'HttpStatusCode.PartialContent' in remote_zip and 'IfMatch' in remote_zip
assert 'MaxNetworkBytes' in remote_zip and 'SiteExplorer.CreateClient' in remote_zip
assert 'response.Content.Headers.ContentEncoding.Count != 0' in remote_zip
print('PASS: selective remote ZIP range/identity checks and bounded public network transport')

geometry = (root / 'Rapid.App/MainWindow.Design.cs').read_text()
assert 'Resources["RapidControlRadius"] = new CornerRadius(4)' in geometry
assert 'Resources["RapidRowCornerRadius"] = new CornerRadius(_settings.ControlRadius)' in geometry
assert '"OverlayCornerRadius", "FlyoutPresenterCornerRadius"' in geometry and 'new CornerRadius(8)' in geometry
assert 'Resources[key] = new CornerRadius(_settings.ControlRadius)' not in geometry
assert 'Table corner radius' in visuals
integrity = (root / 'Rapid.App/Dialogs/TransferInspectorPanels.cs').read_text()
assert 'ChecksumManifest.ImportAsync' in integrity and 'Import checksum list (experimental)' in integrity
assert 'local.Token.ThrowIfCancellationRequested(); if (current != generation) return;' in integrity
assert 'ComputeAsync' not in integrity[integrity.index('import.Click +='):integrity.index('run.Click +=')]
print('PASS: stable Fluent 4/8 DIP geometry independent of table settings; explicit cancellable manifest import without automatic hashing')
