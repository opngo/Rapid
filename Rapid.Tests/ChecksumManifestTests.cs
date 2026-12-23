using Rapid.Core;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunChecksumManifestTests(Runner runner)
    {
        var sha = new string('a', 64); var sha512 = new string('b', 128);
        await runner.Run("manifest GNU text and binary entries match exact basename with spaces", () => {
            var match = ChecksumManifest.Match($"# publisher list\n{sha}  archive one.zip\n{sha512} *archive two.zip\n", "ARCHIVE TWO.zip");
            Assert.Equal("archive two.zip", match.Name, "exact Windows basename"); Assert.Equal(Checksum.Kind.Sha512, match.Algorithm, "algorithm");
            Assert.Equal(sha512, match.Digest, "digest"); return Task.CompletedTask;
        });
        await runner.Run("manifest BSD entries require algorithm and digest length agreement", () => {
            Assert.Equal(sha, ChecksumManifest.Match($"SHA256 (file.zip) = {sha}", "file.zip").Digest, "BSD digest");
            var failed = false; try { ChecksumManifest.Match($"SHA512 (file.zip) = {sha}", "file.zip"); } catch (InvalidDataException) { failed = true; }
            Assert.True(failed, "mismatched label refused"); return Task.CompletedTask;
        });
        await runner.Run("manifest refuses duplicates unsafe names and partial matches", () => {
            foreach (var text in new[] { $"{sha}  a.zip\n{sha}  A.zip", $"{sha}  ../a.zip", $"{sha}  sub/a.zip", $"{sha}  C:\\a.zip", $"{sha}  a.zip:stream", $"{sha}  CON.txt", $"{sha}  unrelated-a.zip", "-----BEGIN PGP SIGNED MESSAGE-----" }) {
                var failed = false; try { ChecksumManifest.Match(text, "a.zip"); } catch (InvalidDataException) { failed = true; }
                Assert.True(failed, "ambiguous/unsupported input rejected");
            }
            return Task.CompletedTask;
        });
        await runner.Run("manifest entry line and byte budgets reject oversized inputs", () => {
            foreach (var text in new[] { new string('x', ChecksumManifest.MaxBytes + 1), new string('x', 2049), string.Join('\n', Enumerable.Range(0, 10001).Select(i => $"{sha}  {i}.zip")) }) {
                var failed = false; try { ChecksumManifest.Match(text, "0.zip"); } catch (InvalidDataException) { failed = true; }
                Assert.True(failed, "budget enforced");
            }
            return Task.CompletedTask;
        });
        await runner.Run("manifest imports bounded local UTF8 BOM without reading listed files", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "SHA256SUMS");
            await File.WriteAllTextAsync(path, $"{sha}  does-not-exist.zip", new System.Text.UTF8Encoding(true));
            var entry = await ChecksumManifest.ImportAsync(path, "does-not-exist.zip"); Assert.Equal(sha, entry.Digest, "manifest only; no payload required/read");
            await File.WriteAllBytesAsync(path, [0xff, 0xff]); var failed = false;
            try { await ChecksumManifest.ImportAsync(path, "does-not-exist.zip"); } catch (System.Text.DecoderFallbackException) { failed = true; }
            Assert.True(failed, "invalid UTF8 refused");
        });
        await runner.Run("manifest cancellation does not produce imported result", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "SHA256SUMS"); await File.WriteAllTextAsync(path, $"{sha}  a.zip");
            using var cancel = new CancellationTokenSource(); cancel.Cancel(); var failed = false;
            try { await ChecksumManifest.ImportAsync(path, "a.zip", cancel.Token); } catch (OperationCanceledException) { failed = true; }
            Assert.True(failed, "cancelled");
        });
    }
}
