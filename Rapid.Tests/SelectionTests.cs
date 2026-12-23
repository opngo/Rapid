using System.Text.Json;
using Rapid.Core;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunSelectionTests(Runner runner)
    {
        await runner.Run("marquee geometry works in all four directions", () => {
            var expected = new SelectionBox(10, 20, 50, 70);
            Assert.Equal(expected, SelectionBox.Between(10, 20, 60, 90), "down right");
            Assert.Equal(expected, SelectionBox.Between(60, 90, 10, 20), "up left");
            Assert.Equal(expected, SelectionBox.Between(10, 90, 60, 20), "up right");
            Assert.Equal(expected, SelectionBox.Between(60, 20, 10, 90), "down left");
            Assert.True(expected.Intersects(new SelectionBox(0, 50, 100, 30)), "partial row intersection");
            Assert.False(expected.Intersects(new SelectionBox(0, 91, 100, 30)), "outside row");
            Assert.False(expected.Intersects(new SelectionBox(0, 0, 0, 0)), "empty container");
            Assert.True(SelectionBox.Between(20, 1, 20, 100).Intersects(new SelectionBox(0, 50, 100, 30)), "vertical drag");
            return Task.CompletedTask;
        });
        await runner.Run("marquee uses scroll-content coordinates across virtualized rows", () => {
            var box = SelectionBox.Between(20, 50 + 100, 90, 90 + 500);
            var earlierRow = new SelectionBox(0, 200, 600, 40);
            var laterRow = new SelectionBox(0, 540, 600, 40);
            Assert.True(box.Intersects(earlierRow) && box.Intersects(laterRow), "both retained and newly realized rows");
            var retreat = SelectionBox.Between(20, 150, 90, 220);
            Assert.True(retreat.Intersects(earlierRow) && !retreat.Intersects(laterRow), "shrinking excludes prior hits");
            return Task.CompletedTask;
        });
        await runner.Run("hidden flag survives store save and service restore without deleting files", () => {
            using var folder = new TempFolder(); var old = DownloadStore.Directory;
            try {
                DownloadStore.Directory = Path.Combine(folder.Path, "data");
                var path = Path.Combine(folder.Path, "keep.bin"); File.WriteAllText(path, "keep these bytes");
                var item = new DownloadItem { Url = "https://example.invalid/keep.bin", TargetDirectory = folder.Path,
                    Name = "keep.bin", FilePath = path, Status = DownloadStatus.Paused, BytesCompleted = 15, IsHidden = true };
                new DownloadStore().Save(new[] { item });
                var service = new DownloadService(new AppSettings()); service.Restore();
                var restored = service.Items.Single();
                Assert.True(restored.IsHidden, "hidden persisted");
                Assert.Equal(DownloadStatus.Paused, restored.Status, "no transfer started");
                Assert.Equal(15L, restored.BytesCompleted, "progress unchanged");
                Assert.Equal("keep these bytes", File.ReadAllText(path), "hide did not touch files");
                restored.IsHidden = false; service.Save();
                Assert.False(new DownloadStore().Load().Single().IsHidden, "unhide persisted");
                Assert.Equal("keep these bytes", File.ReadAllText(path), "unhide did not touch files");
            } finally { DownloadStore.Directory = old; }
            return Task.CompletedTask;
        });
        await runner.Run("older lists default to visible and hiding does not change active state", () => {
            Assert.False(JsonSerializer.Deserialize<DownloadStore.Entry>("{\"Url\":\"https://example.invalid/a\"}")!.IsHidden, "old lists visible");
            var item = new DownloadItem { Url = "https://example.invalid/a", TargetDirectory = ".", Status = DownloadStatus.Downloading, BytesCompleted = 42 };
            item.IsHidden = true;
            Assert.Equal(DownloadStatus.Downloading, item.Status, "hide is not pause");
            Assert.Equal(42L, item.BytesCompleted, "hide is not reset");
            Assert.True(DownloadStore.ToEntries(new[] { item }).Single().IsHidden, "export includes hidden metadata");
            return Task.CompletedTask;
        });
    }
}
