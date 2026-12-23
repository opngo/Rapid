namespace Rapid.Core;

public sealed record ShortcutDefinition(string Id, string Label, string Default);
public readonly record struct ShortcutChord(int Key, bool Control, bool Alt, bool Shift)
{
    public static bool TryRecord(int key, bool control, bool alt, bool shift, out string text)
    {
        var name = key switch {
            46 => "Delete", 27 => "Escape", 32 => "Space", 13 => "Enter", 188 => "Comma",
            >= 112 and <= 123 => "F" + (key - 111),
            >= 65 and <= 90 => ((char)key).ToString(), >= 48 and <= 57 => ((char)key).ToString(), _ => ""
        };
        text = name.Length == 0 ? "" : (control ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + name;
        return text.Length > 0 && TryParse(text, out _);
    }
    public static bool TryParse(string text, out ShortcutChord chord)
    {
        chord = default; var parts = text.Trim().Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        bool ctrl = false, alt = false, shift = false;
        foreach (var part in parts[..^1]) {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) && !ctrl) ctrl = true;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase) && !alt) alt = true;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase) && !shift) shift = true;
            else return false;
        }
        var name = parts[^1].ToUpperInvariant();
        int key = name switch { "DELETE" => 46, "ESCAPE" => 27, "SPACE" => 32, "ENTER" => 13, "COMMA" => 188, _ => 0 };
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0])) key = name[0];
        if (name.StartsWith('F') && int.TryParse(name[1..], out var fn) && fn is >= 1 and <= 12) key = 111 + fn;
        if (key == 0 || (!ctrl && !alt && !shift && key != 46 && key != 27 && key != 32 && key is not (>= 112 and <= 123))) return false;
        if ((alt && key == 115) || (ctrl && alt && key == 46)) return false; // OS-reserved
        chord = new(key, ctrl, alt, shift); return true;
    }
}
public static class KeyboardShortcuts
{
    public static readonly ShortcutDefinition[] Definitions = [
        new("New", "Add download", "Ctrl+N"), new("Torrent", "Open torrent file", "Ctrl+T"),
        new("Paste", "Add clipboard link", "Ctrl+V"), new("Search", "Focus search", "Ctrl+F"),
        new("Settings", "Open Settings", "Ctrl+Comma"), new("Toggle", "Pause / resume selected", "Space"),
        new("PauseAll", "Pause all", "Ctrl+Shift+P"), new("ResumeAll", "Resume all", "Ctrl+Shift+R"),
        new("Details", "Download details", "Alt+Enter"), new("Folder", "Open download folder", "Ctrl+O"),
        new("CopyLink", "Copy selected links", "Ctrl+Shift+C"), new("SelectAll", "Select all downloads", "Ctrl+A"),
        new("Remove", "Remove selected", "Delete"), new("Clear", "Clear search / selection", "Escape"),
        new("Refresh", "Refresh list", "F5"), new("Help", "Help", "F1")
    ];
    public static string Binding(IReadOnlyDictionary<string, string>? custom, ShortcutDefinition definition) =>
        custom is not null && custom.TryGetValue(definition.Id, out var value) ? value : definition.Default;
    public static bool Validate(IReadOnlyDictionary<string, string> bindings, out string error)
    {
        var used = new Dictionary<ShortcutChord, string>();
        foreach (var d in Definitions) {
            var text = Binding(bindings, d); if (string.IsNullOrWhiteSpace(text)) continue;
            if (!ShortcutChord.TryParse(text, out var chord)) { error = $"{d.Label}: enter a valid shortcut."; return false; }
            if (used.TryGetValue(chord, out var other)) { error = $"{d.Label} conflicts with {other}."; return false; }
            used[chord] = d.Label;
        }
        error = ""; return true;
    }
}
