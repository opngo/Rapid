using Microsoft.UI.Xaml.Controls;
using Rapid.App.Dialogs;
using Rapid.Core;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private readonly SemaphoreSlim _fileOpenPrompt = new(1, 1);
    internal async Task OpenAssociatedFilesAsync(IEnumerable<string> paths)
    {
        await _fileOpenPrompt.WaitAsync();
        try {
            foreach (var input in paths) {
                try {
                    if (input.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) && !input.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) {
                        await ConfirmTorrentAsync(Path.GetFullPath(input));
                        continue;
                    }
                    var address = input;
                    if (!input.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) {
                        var file = new FileInfo(input);
                        if (!file.Exists || file.Length > 65536) throw new IOException("Magnet link files must be plain text and no larger than 64 KiB.");
                        address = (await File.ReadAllTextAsync(file.FullName)).Trim().Trim('\uFEFF');
                    }
                    // Parse locally before presenting anything; never execute file contents.
                    var magnet = MonoTorrent.MagnetLink.Parse(address);
                    var form = new MessageWindowForm(
                        (string.IsNullOrWhiteSpace(magnet.Name) ? "Magnet link" : magnet.Name) +
                        "\n\nFile metadata will be fetched from peers after you choose Download. Review the source before continuing.",
                        primaryText: "Download", secondaryText: "Add for later", cancelText: "Cancel", heading: "Open magnet link?");
                    var result = await ShowInWindowAsync(form, "Add magnet link", 540, 300);
                    if (result is not (ContentDialogResult.Primary or ContentDialogResult.Secondary)) continue;
                    if (!await ConfirmNotDuplicateAsync(address)) continue;
                    _downloads.Add(address, _downloads.OptionsFromSettings(result == ContentDialogResult.Primary));
                    ShowActive(); Refresh();
                }
                catch (Exception ex) { await ShowMessageAsync("Could not open this torrent or magnet link: " + ex.Message); }
            }
        } finally { _fileOpenPrompt.Release(); }
    }
}
