using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Input;
using Rapid.Core;
using Windows.System;
using Windows.UI.Core;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private bool _shortcutBusy;
    private async void Shortcut_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Handled || _shortcutBusy) return;
        bool Down(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
        if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows)) return;
        var pressed = new ShortcutChord((int)e.Key, Down(VirtualKey.Control), Down(VirtualKey.Menu), Down(VirtualKey.Shift));
        var action = KeyboardShortcuts.Definitions.FirstOrDefault(d => ShortcutChord.TryParse(KeyboardShortcuts.Binding(_settings.Shortcuts, d), out var chord) && chord == pressed)?.Id;
        if (action is null) return;
        // Never steal editing keys from a text editor or editable dropdown.
        for (var node = e.OriginalSource as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is TextBox or PasswordBox or ComboBox && action is not ("New" or "Torrent" or "Search" or "Settings" or "Help")) return;
            if (pressed.Key == 32 && !pressed.Control && !pressed.Alt && !pressed.Shift && node is ButtonBase or SplitButton) return;
        }
        e.Handled = true; _shortcutBusy = true;
        try {
            var args = new RoutedEventArgs();
            switch (action) {
                case "New": NewDownload_Click(this, args); break;
                case "Torrent": OpenTorrent_Click(this, args); break;
                case "Paste": OpenPasteDialog(); break;
                case "Search": OpenSearch(); break;
                case "Settings": await OpenSettingsAsync(); break;
                case "PauseAll": _downloads.PauseAll(); break;
                case "ResumeAll": _downloads.ResumeAll(); break;
                case "Toggle": foreach (var item in Selection()) { if (item.CanPause) _downloads.Pause(item); else if (item.CanResume) _downloads.Resume(item); } break;
                case "Details": _contextItem = Selection().FirstOrDefault(); Properties_Click(this, args); break;
                case "Folder": if (Selection().Count > 0) OpenContainingFolder_Click(this, args); else OpenFolder_Click(this, args); break;
                case "CopyLink": CopyLink_Click(this, args); break;
                case "SelectAll": DownloadList.SelectAll(); break;
                case "Remove": if (Selection().Count > 0) Delete_Click(this, args); break;
                case "Clear": SearchBox.Text = ""; DownloadList.SelectedItems.Clear(); break;
                case "Refresh": Refresh(); break;
                case "Help": await ShowHelpAsync(); break;
            }
        } catch (Exception ex) { await ShowMessageAsync(ex.Message); }
        finally { _shortcutBusy = false; }
    }
}
