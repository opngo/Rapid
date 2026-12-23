using System.Text.Json;
using Rapid.Core;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunCustomizationTests(Runner runner)
    {
        await runner.Run("speed column labels completed transfers and not paused ones", () => {
            var item = new DownloadItem { Url = "https://example.test/file", TargetDirectory = "downloads", BytesPerSecond = 1234, Status = DownloadStatus.Complete };
            Assert.Equal("Completed", item.SpeedText, "completion wins over stale speed");
            item.BytesPerSecond = 0; item.Status = DownloadStatus.Paused;
            Assert.Equal("—", item.SpeedText, "paused retains idle dash");
            item.Status = DownloadStatus.Downloading; item.BytesPerSecond = 1234;
            Assert.True(item.SpeedText.EndsWith("/s"), "active rate remains");
            return Task.CompletedTask;
        });
        await runner.Run("window surface stays readable over opposite-theme material", () => {
            foreach (var material in new[] { false, true }) foreach (var active in new[] { false, true }) {
                var dark = WindowSurfacePolicy.For(false, material, active);
                var light = WindowSurfacePolicy.For(true, material, active);
                var darkOverWhite = (dark.Alpha * dark.Tone + (255 - dark.Alpha) * 255) / 255d;
                var lightOverBlack = light.Alpha * light.Tone / 255d;
                Assert.True(darkOverWhite < 85, "white DWM fallback cannot wash out dark content");
                Assert.True(lightOverBlack > 185, "dark DWM fallback cannot hide light-theme text");
                if (!active || !material) Assert.Equal((byte)255, dark.Alpha, "inactive/solid surface is opaque");
                else Assert.True(dark.Alpha < 255, "active native material still contributes");
            }
            return Task.CompletedTask;
        });
        await runner.Run("completed inspector retains properties without inventing telemetry", () => {
            var item = new DownloadItem { Url = "https://example.test/file.zip", TargetDirectory = "downloads", PreferredFileName = "file.zip",
                TotalBytes = 3000, BytesCompleted = 3000, Status = DownloadStatus.Complete };
            var facts = InspectorFacts.Activity(item).ToDictionary(p => p.Key, p => p.Value);
            Assert.True(facts.Count >= 12, "useful retained properties");
            Assert.Equal("100% · Completed", facts["Progress"], "completed state");
            Assert.Equal("Idle · 0 B/s", facts["Download rate"], "no fictitious live activity");
            Assert.Equal("0 B", facts["Remaining"], "nothing remaining");
            Assert.True(facts["Completed"].Contains("not recorded"), "do not invent completion timestamp");
            Assert.True(facts["History"].Contains("not recorded"), "no fabricated past speeds");
            return Task.CompletedTask;
        });
        await runner.Run("active inspector computes remaining bytes and ETA safely", () => {
            var item = new DownloadItem { Url = "https://example.test/file", TargetDirectory = "downloads", TotalBytes = 5000, BytesCompleted = 2000,
                BytesPerSecond = 1000, Status = DownloadStatus.Downloading, AutoRetries = 2 };
            var facts = InspectorFacts.Activity(item).ToDictionary(p => p.Key, p => p.Value);
            Assert.Equal(DownloadItem.FormatBytes(3000), facts["Remaining"], "remaining bytes");
            Assert.Equal("0.00:00:03", facts["Time remaining"], "remaining time");
            Assert.Equal("2", facts["Automatic retries"], "retry counter");
            item.TotalBytes = null;
            Assert.Equal("Unknown", InspectorFacts.Activity(item).Single(p => p.Key == "Remaining").Value, "unknown stays unknown");
            return Task.CompletedTask;
        });
        await runner.Run("progress notifications preserve completion and visibility transitions", () => {
            var item = new DownloadItem { Url = "https://example.test/file", TargetDirectory = "downloads" };
            var notifications = new List<string?>(); item.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
            item.TotalBytes = 100; item.BytesCompleted = 50;
            Assert.False(notifications.Contains(nameof(DownloadItem.IsComplete)), "bytes do not change completion state");
            Assert.True(notifications.Contains(nameof(DownloadItem.ShowsProgress)), "byte changes can reveal progress");
            notifications.Clear(); item.Status = DownloadStatus.Complete;
            Assert.True(notifications.Contains(nameof(DownloadItem.IsComplete)) && notifications.Contains(nameof(DownloadItem.ShowsProgress)), "terminal transitions still notify");
            return Task.CompletedTask;
        });
        await runner.Run("acrylic stripes repeat translucent overlays without opaque row fills", () => {
            var alternate = TableStripes.OverlayAlpha(1, .04);
            Assert.True(alternate > 0 && alternate < 40, "subtle translucent contrast");
            for (var i = 0; i < 100; i++) Assert.Equal(i % 2 == 0 ? (byte)0 : alternate, TableStripes.OverlayAlpha(i, .04), "strict repeating parity, not a ramp");
            Assert.Equal((byte)0, TableStripes.OverlayAlpha(1, 0), "zero disables striping");
            Assert.Equal((byte)0, TableStripes.OverlayAlpha(1, -1), "negative clamps");
            Assert.True(TableStripes.OverlayAlpha(1, 10) < 255, "even strongest stripe remains translucent");
            Assert.Equal(TableStripes.OverlayAlpha(1, TableStripes.DefaultOpacity), TableStripes.OverlayAlpha(1, double.NaN), "safe invalid-setting fallback");
            return Task.CompletedTask;
        });
        await runner.Run("subtle row defaults migrate once without changing custom strengths", () => {
            Assert.Equal(.02, new AppSettings().StripeOpacity, "two percent default");
            Assert.Equal((byte)5, TableStripes.OverlayAlpha(1, TableStripes.DefaultOpacity), "gentle alpha");
            var migrate = typeof(AppSettings).GetMethod("Migrate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            foreach (var value in new[] { 0d, .04, .06 }) {
                var setting = new AppSettings { SettingsVersion = 7, StripeOpacity = value }; migrate.Invoke(setting, null);
                Assert.Equal(value == .04 ? .02 : value, setting.StripeOpacity, "only legacy default changes");
                Assert.Equal(9, setting.SettingsVersion, "one-time migration");
                setting.StripeOpacity = .04; migrate.Invoke(setting, null); Assert.Equal(.04, setting.StripeOpacity, "later explicit choice retained");
            }
            return Task.CompletedTask;
        });
        await runner.Run("row containers and icons fit every density without minimum-height padding", () => {
            var expected = new Dictionary<string,double> { ["Compressed"] = 30, ["Compact"] = 40, ["Comfortable"] = 48, ["Spacious"] = 60 };
            foreach (var (density, height) in expected) {
                var metrics = TableRowMetrics.ForDensity(density);
                Assert.Equal(height, metrics.Height, density + " container height");
                Assert.True(metrics.IconSize <= metrics.Height - 2 * metrics.VerticalPadding, density + " icon fits full content slot");
                Assert.True(metrics.VerticalPadding >= 0 && metrics.IconSize > 0, density + " valid bounds");
            }
            Assert.True(TableRowMetrics.ForDensity("Compressed").Height < TableRowMetrics.ForDensity("Compact").Height, "compressed really packs more rows");
            Assert.Equal(TableRowMetrics.ForDensity("Comfortable"), TableRowMetrics.ForDensity(null), "safe fallback");
            return Task.CompletedTask;
        });
        await runner.Run("column defaults use date, not progress; sanitize saved layout", () => {
            var defaults = TableAppearance.Defaults().Where(c => c.Visible).Select(c => c.Key).ToArray();
            Assert.True(defaults.SequenceEqual(new[] { "Name", "Size", "Speed", "Date" }), "default columns");
            var columns = TableAppearance.Normalize(new[] { new DownloadColumn { Key = "Name", Visible = false, Width = double.NaN },
                new DownloadColumn { Key = "Date", Width = 900 }, new DownloadColumn { Key = "Date" }, new DownloadColumn { Key = "Progress" } });
            Assert.Equal(TableAppearance.Keys.Length, columns.Count, "known keys only, no duplicates");
            Assert.True(columns[0].Visible && double.IsFinite(columns[0].Width), "name remains visible");
            Assert.Equal(400d, columns[1].Width, "width bounded");
            return Task.CompletedTask;
        });
        await runner.Run("compressed density, colors and column layout roundtrip", () => {
            var settings = new AppSettings { BackdropMode = "Dark Acrylic", RowDensity = "Compressed", AccentColor = "#FF8800", RowTextColor = "#EEEEEE",
                StripeOpacity = .06, RowFontSize = 12, ShowFileIcons = false, DateDisplayFormat = "yyyy-MM-dd",
                Columns = new() { new DownloadColumn { Key = "Date", Width = 155 }, new DownloadColumn { Key = "Name" } } };
            var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
            Assert.Equal("Dark Acrylic", restored.BackdropMode, "dark acrylic persists");
            Assert.Equal("Compressed", restored.RowDensity, "density"); Assert.Equal("#FF8800", restored.AccentColor, "accent");
            Assert.Equal("Date", restored.Columns[0].Key, "order"); Assert.Equal(155d, restored.Columns[0].Width, "width");
            Assert.False(restored.ShowFileIcons, "icons"); Assert.Equal(12d, restored.RowFontSize, "font");
            return Task.CompletedTask;
        });
        await runner.Run("history preserves unavailable metrics and counter resets", () => {
            var history = new TransferHistory(); var start = DateTimeOffset.UtcNow;
            history.Add(start, null, 100, null, 1000);
            history.Add(start.AddSeconds(2), 40, 200, 30, 1200);
            history.Add(start.AddSeconds(3), 45, 0, null, 5);
            var samples = history.Since(start);
            Assert.True(samples[0].Progress is null && samples[0].LogicalWriteRate is null && samples[0].UploadRate is null, "unknown stays unknown");
            Assert.Equal(100d, samples[1].LogicalWriteRate!.Value, "committed byte delta over actual elapsed time");
            Assert.True(samples[2].LogicalWriteRate is null, "reset is not negative throughput");
            history.Add(start, 99, 1, 1, 1);
            Assert.Equal(3, history.Since(start).Length, "out of order ignored"); return Task.CompletedTask;
        });
        await runner.Run("history is bounded and time filters exclude old samples", () => {
            var history = new TransferHistory(); var start = DateTimeOffset.UtcNow;
            for (var i = 0; i < 4000; i++) history.Add(start.AddSeconds(i), 50, 10, null, i * 10);
            Assert.Equal(TransferHistory.Capacity, history.Since(start).Length, "bounded memory");
            Assert.Equal(60, history.Since(start.AddSeconds(3940)).Length, "time filter"); return Task.CompletedTask;
        });
    }
}
