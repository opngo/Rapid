using System.Text;
using System.Text.RegularExpressions;
namespace Rapid.Core;

public sealed record ChecksumManifestEntry(string Name, string Digest, Checksum.Kind Algorithm);
/// <summary>Strict opt-in publisher-list import. Names are matched, never opened or executed.</summary>
public static class ChecksumManifest
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxEntries = 10000;
    private static readonly Regex Gnu = new(@"^([0-9a-fA-F]{32}|[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|[0-9a-fA-F]{128}) [ *](.+)$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly Regex Bsd = new(@"^(MD5|SHA1|SHA256|SHA512|SHA-1|SHA-256|SHA-512) \((.+)\) = ([0-9a-fA-F]+)$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    public static async Task<ChecksumManifestEntry> ImportAsync(string path, string fileName, CancellationToken token = default)
    {
        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
        if (input.Length > MaxBytes) throw new InvalidDataException("Checksum list exceeds 2 MiB.");
        using var memory = new MemoryStream(); var buffer = new byte[8192];
        while (true) {
            var count = await input.ReadAsync(buffer, token); if (count == 0) break;
            if (memory.Length + count > MaxBytes) throw new InvalidDataException("Checksum list exceeds 2 MiB.");
            memory.Write(buffer, 0, count);
        }
        var text = new UTF8Encoding(false, true).GetString(memory.ToArray()).TrimStart('\uFEFF');
        return await Task.Run(() => Match(text, fileName, token), token);
    }
    public static ChecksumManifestEntry Match(string text, string fileName, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (text.Length > MaxBytes || Encoding.UTF8.GetByteCount(text) > MaxBytes) throw new InvalidDataException("Checksum list exceeds 2 MiB.");
        SafeName(fileName);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ChecksumManifestEntry? found = null; var count = 0;
        using var lines = new StringReader(text);
        while (lines.ReadLine() is { } raw) {
            token.ThrowIfCancellationRequested();
            if (raw.Length > 2048) throw new InvalidDataException("Checksum list line exceeds 2048 characters.");
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            if (++count > MaxEntries) throw new InvalidDataException("Checksum list exceeds 10,000 entries.");
            string name, digest; Checksum.Kind? algorithm;
            var bsd = Bsd.Match(line);
            if (bsd.Success) {
                name = bsd.Groups[2].Value; digest = bsd.Groups[3].Value; algorithm = Checksum.Detect(digest);
                if (algorithm is null || Checksum.Label(algorithm.Value).Replace("-", "") != bsd.Groups[1].Value.Replace("-", ""))
                    throw new InvalidDataException("Checksum algorithm and digest length disagree.");
            } else {
                var gnu = Gnu.Match(line);
                if (!gnu.Success) throw new InvalidDataException("Use plain GNU or BSD hexadecimal checksum entries. Signed, escaped or unsupported lines are not imported.");
                digest = gnu.Groups[1].Value; name = gnu.Groups[2].Value; algorithm = Checksum.Detect(digest);
            }
            SafeName(name);
            if (!names.Add(name)) throw new InvalidDataException("Duplicate or case-colliding filenames make this checksum list ambiguous.");
            if (name.Equals(fileName, StringComparison.OrdinalIgnoreCase)) found = new(name, digest.ToLowerInvariant(), algorithm!.Value);
        }
        return found ?? throw new InvalidDataException("No exact basename match for the selected completed file. Path-based and partial filename matches are not accepted.");
    }
    private static void SafeName(string name)
    {
        if (name.Length is 0 or > 240 || name is "." or ".." || name != name.Trim() || name.EndsWith('.') || name.Any(c => c < 32 || c is '/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*'))
            throw new InvalidDataException("Checksum lists must use plain filenames, not paths, streams or escaped names.");
        var stem = name.Split('.')[0].ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" || Regex.IsMatch(stem, @"^(COM|LPT)[0-9¹²³]$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
            throw new InvalidDataException("Reserved Windows filename in checksum list.");
    }
}
