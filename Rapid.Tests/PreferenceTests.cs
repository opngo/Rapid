using Rapid.Core;
using System.Text.Json;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunPreferenceTests(Runner runner)
    {
        await runner.Run("shortcut recorder turns supported key events into valid canonical chords", () => {
            Assert.True(ShortcutChord.TryRecord(78, true, false, false, out var text), "Ctrl N recorded");
            Assert.Equal("Ctrl+N", text, "canonical letter");
            Assert.True(ShortcutChord.TryRecord(188, true, false, true, out text), "comma recorded");
            Assert.Equal("Ctrl+Shift+Comma", text, "canonical punctuation");
            Assert.True(ShortcutChord.TryRecord(13, false, true, false, out text), "Alt Enter recorded");
            Assert.Equal("Alt+Enter", text, "canonical enter");
            Assert.True(ShortcutChord.TryRecord(116, false, false, false, out text), "function key recorded");
            Assert.Equal("F5", text, "canonical function key");
            Assert.False(ShortcutChord.TryRecord(17, true, false, false, out _), "modifier alone ignored");
            Assert.False(ShortcutChord.TryRecord(65, false, false, false, out _), "plain typing rejected");
            Assert.False(ShortcutChord.TryRecord(115, false, true, false, out _), "Alt F4 reserved");
            Assert.False(ShortcutChord.TryRecord(46, true, true, false, out _), "secure attention reserved");
            return Task.CompletedTask;
        });
        await runner.Run("default keyboard shortcuts are valid and distinct", () => {
            Assert.True(KeyboardShortcuts.Validate(new Dictionary<string,string>(), out var error), error);
            Assert.Equal(16, KeyboardShortcuts.Definitions.Length, "actions");
            return Task.CompletedTask;
        });
        await runner.Run("shortcut conflicts and OS-reserved combinations are rejected", () => {
            Assert.False(KeyboardShortcuts.Validate(new Dictionary<string,string> { ["New"] = "Ctrl+F" }, out _), "duplicate blocked");
            Assert.False(ShortcutChord.TryParse("Alt+F4", out _), "OS close not rebound");
            Assert.False(ShortcutChord.TryParse("Ctrl+Alt+Delete", out _), "secure attention not rebound");
            Assert.False(ShortcutChord.TryParse("Q", out _), "plain typing not captured");
            Assert.False(ShortcutChord.TryParse("Ctrl+Ctrl+X", out _), "duplicate modifiers invalid");
            Assert.False(ShortcutChord.TryParse("Ctrl+Magic", out _), "unknown key invalid");
            return Task.CompletedTask;
        });
        await runner.Run("shortcuts can be changed or disabled", () => {
            Assert.True(KeyboardShortcuts.Validate(new Dictionary<string,string> { ["New"] = "Alt+N", ["Paste"] = "" }, out var error), error);
            Assert.True(ShortcutChord.TryParse("shift+CTRL+c", out var first), "case independent");
            Assert.True(ShortcutChord.TryParse("Ctrl+Shift+C", out var second), "standard order");
            Assert.Equal(first, second, "modifier ordering normalized");
            return Task.CompletedTask;
        });
        await runner.Run("appearance and keyboard customizations roundtrip", () => {
            var settings = new AppSettings { RowDensity = "Compact", ProgressTintOpacity = .40, AcrylicTintOpacity = .30,
                AcrylicLuminosityOpacity = .20, WindowWidth = 1100, WindowHeight = 740, Shortcuts = new() { ["Search"] = "Alt+F" } };
            var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
            Assert.Equal("Compact", restored.RowDensity, "density saved");
            Assert.Equal(.30, restored.AcrylicTintOpacity, "acrylic saved");
            Assert.Equal("Alt+F", restored.Shortcuts["Search"], "binding saved");
            Assert.Equal(1100, restored.WindowWidth, "window size saved");
            return Task.CompletedTask;
        });
    }
}
