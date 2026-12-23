using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;

namespace Rapid.App.Dialogs;

public sealed partial class SettingsDialog
{
    private readonly List<Action> _featureSavers = [];
    private IEnumerable<UIElement> BuildFeatureOptions()
    {
        ToggleSwitch Flag(bool value, Action<bool> save) {
            var toggle = Toggle(value); _featureSavers.Add(() => save(toggle.IsOn)); return toggle;
        }
        ComboBox Choice(string value, string[] choices, Action<string> save) {
            var box = new ComboBox { ItemsSource = choices, SelectedItem = value, MinWidth = 140 };
            _featureSavers.Add(() => save(box.SelectedItem as string ?? choices[0])); return box;
        }
        var quality = Choice(_settings.VideoQuality == 0 ? "Highest" : _settings.VideoQuality + "p",
            ["Highest", "2160p", "1440p", "1080p", "720p", "480p", "360p"], value => _settings.VideoQuality = int.TryParse(value.TrimEnd('p'), out var height) ? height : 0);
        var cookie = new TextBox { Text = _settings.YtCookieFile, PlaceholderText = "No cookie file imported", IsReadOnly = true };
        _featureSavers.Add(() => _settings.YtCookieFile = cookie.Text);
        var import = PushButton("Import…", async (_, _) => {
            var picker = new Windows.Storage.Pickers.FileOpenPicker(); picker.FileTypeFilter.Add(".txt");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _owner);
            if (await picker.PickSingleFileAsync() is { } file) cookie.Text = file.Path;
        });
        var clear = PushButton("Clear", (_, _) => cookie.Text = "");
        yield return GroupTitle("YouTube and site video");
        yield return Hint("Only download content you are authorized to access. Cookies may grant account access: import a Netscape-format cookies.txt file you trust. Rapid passes its path only to yt-dlp; clearing does not delete your original file. Preferences apply to new runs; explicit format choices win. Audio quality applies when audio is converted, not to lossless stream copies.");
        yield return Card(
            StackRow("YouTube cookies", "Explicit file import; no automatic browser-account extraction.", new StackPanel { Spacing = 6, Children = { cookie, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { import, clear } } } }),
            Row("Default video quality", "Maximum height; Highest has no cap.", quality),
            Row("Preferred video codec", "Preference at the chosen quality; not a promise to transcode.", Choice(_settings.VideoCodec, ["auto", "h264", "vp9", "av1"], value => _settings.VideoCodec = value)),
            Row("Default audio quality", null, Choice(_settings.AudioQuality, ["Highest", "320K", "256K", "192K", "128K"], value => _settings.AudioQuality = value)),
            Row("Embed metadata", "Title, author and other metadata reported by the source. Requires ffmpeg.", Flag(_settings.EmbedMetadata, value => _settings.EmbedMetadata = value)),
            Row("Embed chapters", "Embed chapter markers when supplied by the site. Requires ffmpeg.", Flag(_settings.EmbedChapters, value => _settings.EmbedChapters = value)));
        yield return GroupTitle("arXiv");
        yield return Card(
            Row("Parse arXiv links and IDs", "Convert abs/pdf links and paper IDs to PDFs; retrieve paper titles when available.", Flag(_settings.ParseArxiv, value => _settings.ParseArxiv = value)),
            Row("Download TeX source by default", "Add a separate source-archive task; availability depends on the paper.", Flag(_settings.ArxivSource, value => _settings.ArxivSource = value)),
            Row("Download BibTeX by default", "Add a separate .bib task using arXiv's citation endpoint.", Flag(_settings.ArxivBibtex, value => _settings.ArxivBibtex = value)));
        yield return GroupTitle("Opt-in download mirrors");
        yield return Hint("Third-party mirrors can see public download URLs and can return different file contents. Use only services you trust and verify publisher checksums. No proxy list is bundled. Authenticated, cookie-bearing, signed/query-bearing URLs bypass mirrors. Mirrors are attempted in listed order, then direct. Network failures after normal engine retries move to the next route; range/validator checks still govern resume. Disk failures and cancellation never trigger failover.");
        var github = new TextBox { Text = _settings.GithubProxySites, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60, PlaceholderText = "HTTPS prefix URLs, one per line" };
        var hf = new TextBox { Text = _settings.HuggingFaceProxySites, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60, PlaceholderText = "HTTPS mirror roots, one per line" };
        _featureSavers.Add(() => { _settings.GithubProxySites = github.Text; _settings.HuggingFaceProxySites = hf.Text; });
        yield return Card(
            Row("GitHub release acceleration", "Public github.com release assets only. Prefix mirrors receive /https://github.com/…", Flag(_settings.GithubAcceleration, value => _settings.GithubAcceleration = value)),
            StackRow("GitHub proxy sites", null, github),
            Row("Hugging Face acceleration", "Public huggingface.co /resolve/ files only. Mirror roots preserve the file path.", Flag(_settings.HuggingFaceAcceleration, value => _settings.HuggingFaceAcceleration = value)),
            StackRow("Hugging Face mirror sites", null, hf));
        var latency = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        var refresh = PushButton("Refresh latency", async (_, _) => {
            latency.Text = "Probing configured HTTPS origins…";
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false }) { Timeout = TimeSpan.FromSeconds(4) };
            var origins = (github.Text + "\n" + hf.Text).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(text => Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0 ? uri.GetLeftPart(UriPartial.Authority) : null)
                .Where(text => text is not null).Distinct().Take(8).ToArray();
            var results = await Task.WhenAll(origins.Select(async origin => {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try { using var request = new HttpRequestMessage(HttpMethod.Head, origin); using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead); return $"{origin}: {clock.ElapsedMilliseconds} ms · HTTP {(int)response.StatusCode}"; }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { return origin + ": unavailable"; }
            }));
            latency.Text = results.Length == 0 ? "Add a trusted HTTPS mirror first." : string.Join("\n", results) + "\nOrigin response latency only; not file throughput or a trust guarantee.";
        });
        yield return Card(StackRow("Mirror latency (reference only)", "Manual probe; no background benchmark or automatic trust ranking.", new StackPanel { Spacing = 6, Children = { refresh, latency } }));
        yield return GroupTitle("Download redistribution");
        var size = new NumberBox { Minimum = 256, Maximum = 65536, Value = _settings.MinimumRedistributionKiB, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        _featureSavers.Add(() => _settings.MinimumRedistributionKiB = double.IsFinite(size.Value) ? (int)Math.Clamp(size.Value, 256, 65536) : 256);
        yield return Card(Row("Minimum redistributed piece", "KiB. An idle worker splits a range only when both halves meet this size. Connection limits/auto-boost are on Network.", size));
        yield return GroupTitle("Completion and taskbar");
        yield return Card(
            Row("Notification style", "Popup, in-app bar, or disabled. The completion announcement switch on Downloads still applies.", Choice(_settings.NotificationStyle, ["Popup", "In-app", "Disabled"], value => _settings.NotificationStyle = value)),
            Row("Download completion sound", "Independent of visual notifications; uses the Windows notification sound.", Flag(_settings.CompletionSound, value => _settings.CompletionSound = value)),
            Row("Show download progress in taskbar", null, Flag(_settings.TaskbarProgressEnabled, value => _settings.TaskbarProgressEnabled = value)));
        yield return GroupTitle("Command line and storage");
        var integration = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        var installCli = PushButton("Install command", (_, _) => {
            try { integration.Text = Rapid.App.Services.CommandLineIntegration.Install(); }
            catch (Exception ex) { integration.Text = "Command installation failed: " + ex.Message; }
        });
        var storage = new TextBlock { Text = (PortableStorage.IsPortable ? "Portable mode: " : "User mode: ") + DownloadStore.Directory, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        var switchMode = PushButton(PortableStorage.IsPortable ? "Switch to user mode" : "Switch to portable mode", (_, _) => {
            try { PortableStorage.Schedule(!PortableStorage.IsPortable); storage.Text = "Storage switch scheduled for restart. Source data is retained; any existing destination is backed up. Quit all Rapid instances and restart. Downloaded files stay where they are. Machine-protected sign-ins may not work on another PC. Reinstall the CLI after switching."; }
            catch (Exception ex) { storage.Text = "Could not schedule switch: " + ex.Message; }
        });
        yield return Card(StackRow("Command line tool", "Adds rapid.cmd to your user PATH. Headless downloads, static website mirroring and file discovery on the same engine. No GUI required; CLI jobs appear read-only in the app. See cli/clisyntax.md.", new StackPanel { Spacing = 6, Children = { installCli, integration } }),
            StackRow("Configuration data storage", "Explicit immediate maintenance action, not reverted by Cancel. Migration runs next start, not while downloads write state. All Rapid instances must be closed. Settings and sign-ins are sensitive: protect the portable folder.", new StackPanel { Spacing = 6, Children = { storage, switchMode } }));
        yield return GroupTitle("Runtime location and maintenance");
        var directory = new TextBox { Text = _settings.ToolDirectory, PlaceholderText = "Default: " + Path.Combine(DownloadStore.Directory, "tools") };
        _featureSavers.Add(() => { _settings.ToolDirectory = directory.Text.Trim(); ToolBox.CustomDirectory = _settings.ToolDirectory; });
        var browse = PushButton("Browse…", async (_, _) => {
            var picker = new Windows.Storage.Pickers.FolderPicker(); picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _owner);
            if (await picker.PickSingleFolderAsync() is { } folder) directory.Text = folder.Path;
        });
        yield return Card(StackRow("yt-dlp / ffmpeg install folder", "Absolute folder path; empty restores the default. Save before installing/updating. Existing tools are not moved or deleted.", new StackPanel { Spacing = 6, Children = {
            directory, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { browse, PushButton("Default", (_, _) => directory.Text = "") } }
        } }));
        foreach (var tool in new[] { Tool.YtDlp, Tool.Ffmpeg }) {
            var status = new TextBlock { Text = ToolBox.Resolve(tool), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            var version = PushButton("Check version", async (_, _) => status.Text = await ToolBox.VersionAsync(tool) + "\n" + ToolBox.Resolve(tool));
            var remove = PushButton("Remove private copy", (_, _) => {
                try { ToolBox.RemoveLocal(tool); status.Text = "Private copy removed. PATH copies are not changed."; RefreshComponents(); }
                catch (Exception ex) { status.Text = ex.Message; }
            });
            yield return Card(StackRow(ToolBox.DisplayName(tool), "Install/update with the verified-download controls above. Close active transfers before changing components.", new StackPanel { Spacing = 6, Children = { status, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { version, remove } } } }));
        }
    }
}
