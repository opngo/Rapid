using Rapid.Core;
using System.Text.Json;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunTransferVisualTests(Runner runner)
    {
        await runner.Run("progress ramp endpoints interpolation and clamping", () => {
            Assert.Equal("#FF0000", TransferVisuals.ProgressColor(0, "#FF0000", "#00FF00"), "red start");
            Assert.Equal("#00FF00", TransferVisuals.ProgressColor(100, "#FF0000", "#00FF00"), "green finish");
            Assert.Equal("#808000", TransferVisuals.ProgressColor(50, "#FF0000", "#00FF00"), "channel interpolation");
            Assert.Equal("#00FF00", TransferVisuals.ProgressColor(999, "#FF0000", "#00FF00"), "upper clamp");
            Assert.Equal("#FF0000", TransferVisuals.ProgressColor(double.NaN, "#FF0000", "#00FF00"), "nonfinite clamp"); return Task.CompletedTask;
        });
        await runner.Run("visual preferences default yellow Fluent corners and survive serialization", () => {
            var defaults = new AppSettings(); Assert.Equal("#FFD54F", defaults.SelectionColor, "yellow default"); Assert.Equal(4d, defaults.ControlRadius, "Fluent table default"); Assert.True(defaults.ProgressColorRamp && defaults.SmoothHistory, "ramp and smooth default");
            var settings = new AppSettings { SelectionColor = "#AA9988", ControlRadius = 8, ProgressStartColor = "#112233", GraphUploadColor = "#445566", SmoothHistory = false };
            var loaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
            Assert.Equal(settings.SelectionColor, loaded.SelectionColor, "selection persisted"); Assert.Equal(8d, loaded.ControlRadius, "radius persisted"); Assert.False(loaded.SmoothHistory, "curve mode persisted"); return Task.CompletedTask;
        });
        await runner.Run("legacy square geometry migrates once and table-only choices survive", () => {
            var migrate = typeof(AppSettings).GetMethod("Migrate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var old = new AppSettings { SettingsVersion = 6, ControlRadius = 0 }; migrate.Invoke(old, null);
            Assert.Equal(4d, old.ControlRadius, "legacy zero repaired"); Assert.Equal(9, old.SettingsVersion, "migration version");
            old.ControlRadius = 0; migrate.Invoke(old, null); Assert.Equal(0d, old.ControlRadius, "new explicit table-only square preserved");
            var custom = new AppSettings { SettingsVersion = 6, ControlRadius = 8 }; migrate.Invoke(custom, null); Assert.Equal(8d, custom.ControlRadius, "custom table choice kept");
            var invalid = new AppSettings { ControlRadius = double.NaN }; typeof(AppSettings).GetMethod("Clamp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(invalid, null); Assert.Equal(4d, invalid.ControlRadius, "invalid radius falls back to Fluent default");
            return Task.CompletedTask;
        });
        await runner.Run("visual hex validation rejects malformed inputs without losing prior color", () => {
            Assert.Equal("#AABBCC", TransferVisuals.Color("#aabbcc", "#000000"), "normalize hex");
            foreach (var invalid in new[] { "", "red", "#GG0000", "#123", "#00000000" }) Assert.Equal("#123456", TransferVisuals.Color(invalid, "#123456"), "fallback " + invalid);
            return Task.CompletedTask;
        });
        await runner.Run("subtle selection migrates old default once and preserves custom strengths", () => {
            Assert.Equal(.14, new AppSettings().SelectionOpacity, "subtle default");
            var migrate = typeof(AppSettings).GetMethod("Migrate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var old = new AppSettings { SettingsVersion = 8, SelectionOpacity = .3 }; migrate.Invoke(old, null);
            Assert.Equal(.14, old.SelectionOpacity, "old default softened"); Assert.Equal(9, old.SettingsVersion, "one-time migration");
            old.SelectionOpacity = .3; migrate.Invoke(old, null); Assert.Equal(.3, old.SelectionOpacity, "later explicit 30 percent kept");
            foreach (var opacity in new[] { 0d, .1, .42, .8 }) {
                var custom = new AppSettings { SettingsVersion = 8, SelectionOpacity = opacity }; migrate.Invoke(custom, null);
                Assert.Equal(opacity, custom.SelectionOpacity, "custom strength retained");
            }
            Assert.Equal(0d, SelectionHighlight.ClampOpacity(-1), "lower slider bound");
            Assert.Equal(.8, SelectionHighlight.ClampOpacity(2), "upper slider bound");
            Assert.Equal(.14, SelectionHighlight.ClampOpacity(double.NaN), "invalid fallback");
            return Task.CompletedTask;
        });
        await runner.Run("picker hex and System colors normalize and retain last valid draft", () => {
            Assert.Equal("#AABBCC", TransferVisuals.SettingsColor(" #aabbcc ", "System", true), "picker/manual hex");
            Assert.Equal("System", TransferVisuals.SettingsColor(" system ", "#123456", true), "system reset");
            Assert.Equal("#123456", TransferVisuals.SettingsColor("#GGHHII", "#123456", true), "invalid input retains previous color");
            Assert.Equal("#123456", TransferVisuals.SettingsColor("System", "#123456"), "no System for fixed graph colors");
            return Task.CompletedTask;
        });
        await runner.Run("stationary progress samples retain honest plateau and unavailable I/O", () => {
            var history = new TransferHistory(); var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < 4; i++) history.Add(now.AddSeconds(i), 100, 0, null, null);
            var samples = history.Since(now); Assert.Equal(4, samples.Length, "plateau sampled every observed second");
            Assert.True(samples.All(s => s.Progress == 100 && s.UploadRate is null && s.LogicalWriteRate is null), "no fabricated IO"); return Task.CompletedTask;
        });
    }
}
