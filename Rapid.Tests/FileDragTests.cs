using Rapid.Core;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunFileDragTests(Runner runner)
    {
        await runner.Run("file drag copy move and Ctrl modes select intended operations", () => {
            foreach (var ctrl in new[] { false, true }) {
                Assert.True(FileDragPolicy.ShouldCopy("Copy", ctrl), "copy mode remains copy");
                Assert.False(FileDragPolicy.ShouldCopy("Move", ctrl), "move mode remains move");
                Assert.Equal(ctrl, FileDragPolicy.ShouldCopy("MoveCtrlCopy", ctrl), "Ctrl-copy hybrid");
            }
            Assert.Equal("MoveCtrlCopy", FileDragPolicy.NormalizeMode(null), "migration default");
            Assert.False(FileDragPolicy.ShouldCopy("invalid", false), "invalid mode normalizes to move by default");
            return Task.CompletedTask;
        });
        await runner.Run("file drag exports known completed files and folders once", () => {
            using var temp = new TempFolder(); var file = Path.Combine(temp.Path, "a.txt"); File.WriteAllText(file, "payload");
            var item = new DownloadItem { Url = "https://example.com/a", TargetDirectory = temp.Path, FilePath = file, Status = DownloadStatus.Complete };
            var folder = new DownloadItem { Url = "magnet:?xt=urn:btih:123", TargetDirectory = temp.Path, FilePath = temp.Path, Status = DownloadStatus.Complete };
            var paths = FileDragPolicy.GetPaths([item, item, folder]); Assert.Equal(2, paths.Length, "dedup and folder support");
            Assert.Equal("payload", File.ReadAllText(file), "source not changed"); return Task.CompletedTask;
        });
        await runner.Run("file drag rejects incomplete missing guessed and mixed outputs", () => {
            using var temp = new TempFolder(); var path = Path.Combine(temp.Path, "a.txt"); File.WriteAllText(path, "payload");
            var valid = new DownloadItem { Url = "https://example.com/a", TargetDirectory = temp.Path, FilePath = path, Status = DownloadStatus.Complete };
            foreach (var bad in new[] {
                new DownloadItem { Url = valid.Url, TargetDirectory = temp.Path, FilePath = path, Status = DownloadStatus.Downloading },
                new DownloadItem { Url = valid.Url, TargetDirectory = temp.Path, Name = "a.txt", Status = DownloadStatus.Complete },
                new DownloadItem { Url = valid.Url, TargetDirectory = temp.Path, FilePath = path + ".missing", Status = DownloadStatus.Complete },
                new DownloadItem { Url = valid.Url, TargetDirectory = temp.Path, FilePath = path, Status = DownloadStatus.Complete, ExternalSessionId = "cli-owner" } }) {
                var refused = false; try { FileDragPolicy.GetPaths([valid, bad]); } catch (InvalidOperationException) { refused = true; }
                Assert.True(refused, "whole mixed selection refused, not silently partial");
            }
            return Task.CompletedTask;
        });
    }
}
