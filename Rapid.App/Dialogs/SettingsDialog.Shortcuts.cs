using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Input;
using Rapid.Core;
using Windows.System;
using Windows.UI.Core;
using static Rapid.App.Dialogs.FormKit;

namespace Rapid.App.Dialogs;

public sealed partial class SettingsDialog
{
    public event EventHandler? ButtonStateChanged;
    private readonly Dictionary<string, TextBox> _shortcutEditors = new();
    private readonly TextBlock _shortcutError = new() { TextWrapping = TextWrapping.Wrap };
    private string? _recordingShortcut;
    private Button? _recordButton;
    private void StopShortcutRecording()
    {
        if (_recordButton is not null) _recordButton.Content = "Record";
        _recordButton = null; _recordingShortcut = null;
    }
    private IEnumerable<UIElement> BuildShortcuts()
    {
        yield return Hint("Click Record, then press a key combination. Escape cancels recording; Tab leaves the recorder. Disable removes a binding. Restore resets defaults. Conflicts are checked before Save; changes stay in this window until saved.");
        PreviewKeyDown += RecordShortcut_KeyDown;
        Unloaded += (_, _) => StopShortcutRecording();
        foreach (var definition in KeyboardShortcuts.Definitions) {
            var editor = new TextBox { Text = KeyboardShortcuts.Binding(_settings.Shortcuts, definition), IsReadOnly = true, IsTabStop = false, Width = 150, PlaceholderText = "Disabled" };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(editor, definition.Label + " shortcut");
            _shortcutEditors[definition.Id] = editor;
            editor.TextChanged += (_, _) => ValidateShortcuts();
            var record = new Button { Content = "Record", MinWidth = 88, CornerRadius = new CornerRadius(4) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(record, "Record shortcut for " + definition.Label);
            record.Click += (_, _) => {
                if (_recordingShortcut == definition.Id) { StopShortcutRecording(); return; }
                StopShortcutRecording(); _recordingShortcut = definition.Id; _recordButton = record;
                record.Content = "Press keys…"; record.Focus(FocusState.Programmatic);
            };
            record.LostFocus += (_, _) => { if (_recordButton == record) StopShortcutRecording(); };
            var clear = new Button { Content = "Disable", CornerRadius = new CornerRadius(4) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(clear, "Disable shortcut for " + definition.Label);
            clear.Click += (_, _) => { StopShortcutRecording(); editor.Text = ""; };
            yield return Row(definition.Label, null, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { editor, record, clear } });
        }
        var reset = new Button { Content = "Restore default shortcuts" };
        reset.Click += (_, _) => {
            StopShortcutRecording();
            foreach (var definition in KeyboardShortcuts.Definitions) _shortcutEditors[definition.Id].Text = definition.Default;
            ValidateShortcuts();
        };
        yield return reset; yield return _shortcutError;
        ValidateShortcuts();
    }
    private void RecordShortcut_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_recordingShortcut is not { } id) return;
        if (e.Key == VirtualKey.Tab) { StopShortcutRecording(); return; }
        e.Handled = true;
        if (e.Key == VirtualKey.Escape) { StopShortcutRecording(); return; }
        bool Down(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
        if (e.Key is VirtualKey.Control or VirtualKey.Menu or VirtualKey.Shift or VirtualKey.LeftControl or VirtualKey.RightControl or VirtualKey.LeftMenu or VirtualKey.RightMenu or VirtualKey.LeftShift or VirtualKey.RightShift) return;
        if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows)
            || !ShortcutChord.TryRecord((int)e.Key, Down(VirtualKey.Control), Down(VirtualKey.Menu), Down(VirtualKey.Shift), out var text)) {
            _recordButton!.Content = "Try another…"; return;
        }
        _shortcutEditors[id].Text = text;
        StopShortcutRecording();
    }
    private void ValidateShortcuts()
    {
        if (_shortcutEditors.Count != KeyboardShortcuts.Definitions.Length) return;
        KeyboardShortcuts.Validate(_shortcutEditors.ToDictionary(p => p.Key, p => p.Value.Text.Trim()), out var error);
        _shortcutError.Text = error;
        ButtonStateChanged?.Invoke(this, EventArgs.Empty);
    }
}
