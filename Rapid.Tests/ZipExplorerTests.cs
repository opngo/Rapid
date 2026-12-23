using Rapid.Core;
using System.IO.Compression;
namespace Rapid.Tests;
public static partial class Program
{
    private static string MakeZip(string folder, params (string Name, string Text)[] entries)
    {
        var path = Path.Combine(folder, Guid.NewGuid() + ".zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in entries) { var entry = zip.CreateEntry(name, CompressionLevel.NoCompression); using var writer = new StreamWriter(entry.Open()); writer.Write(text); }
        return path;
    }
    private static async Task RunZipExplorerTests(Runner runner)
    {
        await runner.Run("ZIP selective extraction writes only chosen files into a new folder", async () => {
            using var folder = new TempFolder(); var path = MakeZip(folder.Path, ("one.txt", "first"), ("sub/two.txt", "second"));
            var entries = await ZipExplorer.InspectAsync(path); Assert.Equal(2, entries.Length, "listed files");
            var output = await ZipExplorer.ExtractAsync(path, [entries[1]], folder.Path);
            Assert.Equal("second", File.ReadAllText(Path.Combine(output, "sub", "two.txt")), "selected payload");
            Assert.False(File.Exists(Path.Combine(output, "one.txt")), "unselected file not extracted");
            Assert.True(File.Exists(path), "original archive retained");
        });
        await runner.Run("ZIP rejects traversal absolute device stream and case collision paths", async () => {
            using var folder = new TempFolder();
            foreach (var name in new[] { "../escape", "/rooted", "C:/drive", "a\\b", "CON.txt", "dir/a:stream", "a./file", "aux", "COM1.txt" }) {
                var path = MakeZip(folder.Path, (name, "bad")); var refused = false;
                try { await ZipExplorer.InspectAsync(path); } catch (InvalidDataException) { refused = true; }
                Assert.True(refused, "unsafe name " + name);
            }
            var collision = MakeZip(folder.Path, ("a.txt", "a"), ("A.txt", "b")); var failed = false;
            try { await ZipExplorer.InspectAsync(collision); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "case collision rejected cross-platform");
        });
        await runner.Run("ZIP rejects links file-directory collisions and compression bombs", async () => {
            using var folder = new TempFolder();
            var link = Path.Combine(folder.Path, "link.zip");
            using (var zip = ZipFile.Open(link, ZipArchiveMode.Create)) { var entry = zip.CreateEntry("link"); entry.ExternalAttributes = unchecked((int)0xa1ff0000); }
            var conflict = MakeZip(folder.Path, ("dir", "file"), ("dir/child", "child"));
            var bomb = Path.Combine(folder.Path, "bomb.zip");
            using (var zip = ZipFile.Open(bomb, ZipArchiveMode.Create)) { var entry = zip.CreateEntry("huge.txt", CompressionLevel.SmallestSize); using var writer = new StreamWriter(entry.Open()); writer.Write(new string('x', 1000000)); }
            foreach (var path in new[] { link, conflict, bomb }) { var failed = false; try { await ZipExplorer.InspectAsync(path); } catch (InvalidDataException) { failed = true; } Assert.True(failed, "unsafe archive rejected"); }
        });
        await runner.Run("ZIP preflight refuses encryption and inconsistent directory counts", async () => {
            using var folder = new TempFolder();
            foreach (var encrypted in new[] { true, false }) {
                var path = MakeZip(folder.Path, ("a.txt", "hello")); var bytes = File.ReadAllBytes(path);
                if (encrypted) { var signature = new byte[] { 0x50, 0x4b, 0x01, 0x02 }; var index = bytes.AsSpan().IndexOf(signature); bytes[index + 8] |= 1; }
                else { bytes[^12] = 2; } // EOCD total entry count differs from per-disk count.
                File.WriteAllBytes(path, bytes); var failed = false;
                try { await ZipExplorer.InspectAsync(path); } catch (InvalidDataException) { failed = true; }
                Assert.True(failed, "unsafe directory rejected before extraction");
            }
        });
        await runner.Run("ZIP changed selection and cancellation publish no extraction folder", async () => {
            using var folder = new TempFolder(); var path = MakeZip(folder.Path, ("one.txt", "first")); var entries = await ZipExplorer.InspectAsync(path);
            var failed = false; try { await ZipExplorer.ExtractAsync(path, [entries[0] with { Length = 99 }], folder.Path); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "changed entry selection rejected");
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel(); failed = false;
            try { await ZipExplorer.ExtractAsync(path, entries, folder.Path, token: cancelled.Token); } catch (OperationCanceledException) { failed = true; }
            Assert.True(failed, "cancelled"); Assert.Equal(0, Directory.GetDirectories(folder.Path).Length, "no staging or published folder");
        });
        await runner.Run("ZIP corrupt stored bytes fail CRC and clean up staging", async () => {
            using var folder = new TempFolder(); var path = MakeZip(folder.Path, ("one.txt", "unique_payload_value")); var entries = await ZipExplorer.InspectAsync(path);
            var bytes = File.ReadAllBytes(path); var payload = System.Text.Encoding.UTF8.GetBytes("unique_payload_value");
            var offset = bytes.AsSpan().IndexOf(payload); Assert.True(offset >= 0, "stored payload located"); bytes[offset] ^= 1; File.WriteAllBytes(path, bytes);
            var failed = false; try { await ZipExplorer.ExtractAsync(path, entries, folder.Path); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "CRC mismatch rejected"); Assert.Equal(0, Directory.GetDirectories(folder.Path).Length, "staging cleaned");
        });
        await runner.Run("ZIP rejects duplicate selection and linked destinations", async () => {
            using var folder = new TempFolder(); var path = MakeZip(folder.Path, ("a.txt", "hello")); var entries = await ZipExplorer.InspectAsync(path); var failed = false;
            try { await ZipExplorer.ExtractAsync(path, [entries[0], entries[0]], folder.Path); } catch (ArgumentException) { failed = true; }
            Assert.True(failed, "duplicate selection rejected");
            if (!OperatingSystem.IsWindows()) { var link = Path.Combine(folder.Path, "alias"); Directory.CreateSymbolicLink(link, folder.Path); failed = false; try { await ZipExplorer.ExtractAsync(path, entries, link); } catch (IOException) { failed = true; } Assert.True(failed, "linked output refused"); Directory.Delete(link); }
        });
    }
}
