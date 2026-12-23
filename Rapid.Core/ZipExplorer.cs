using System.IO.Compression;

namespace Rapid.Core;
public sealed record ZipMember(int Index, string Name, long Length, long CompressedLength)
{
    public override string ToString() => $"{Name}  ·  {DownloadItem.FormatBytes(Length)}";
}

/// <summary>Bounded local ZIP inspection and selected extraction; no remote range/download claims.</summary>
public static class ZipExplorer
{
    public const long MaxArchiveBytes = 2L * 1024 * 1024 * 1024;
    public const long MaxExtractedBytes = 1024L * 1024 * 1024;
    public const int MaxEntries = 10000;
    public static async Task<ZipMember[]> InspectAsync(string path, CancellationToken token = default) => await Task.Run(() => {
        using var file = Open(path); using var zip = new ZipArchive(file, ZipArchiveMode.Read); return Inspect(zip, token);
    }, token);
    private static FileStream Open(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > MaxArchiveBytes) { file.Dispose(); throw new InvalidDataException("Archive exceeds the 2 GiB experimental limit."); }
        try { Preflight(file); file.Position = 0; return file; } catch { file.Dispose(); throw; }
    }
    internal static void Preflight(Stream file)
    {
        // Bound central-directory parsing before ZipArchive allocates its entry objects.
        var tail = new byte[(int)Math.Min(file.Length, 65557)]; file.Position = file.Length - tail.Length; file.ReadExactly(tail);
        var marker = -1;
        for (var i = tail.Length - 22; i >= 0; i--) if (System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(i)) == 0x06054b50 && i + 22 + System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(i + 20)) == tail.Length) { marker = i; break; }
        if (marker < 0) throw new InvalidDataException("ZIP end record not found.");
        ushort U16(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(marker + offset));
        uint U32(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(marker + offset));
        var count = U16(10); var bytes = U32(12); var start = U32(16); var absoluteEnd = file.Length - tail.Length + marker;
        if (U16(4) != 0 || U16(6) != 0 || U16(8) != count || count == ushort.MaxValue || bytes == uint.MaxValue || start == uint.MaxValue) throw new InvalidDataException("ZIP64 and split archives are not supported by this experimental explorer.");
        if (count > MaxEntries || bytes > 8 * 1024 * 1024 || (long)start + bytes != absoluteEnd) throw new InvalidDataException("Invalid or oversized ZIP directory.");
        file.Position = start; var header = new byte[46]; long consumed = 0;
        for (var index = 0; index < count; index++) {
            if (consumed + header.Length > bytes) throw new InvalidDataException("Truncated ZIP directory.");
            file.ReadExactly(header);
            if (System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x02014b50) throw new InvalidDataException("Invalid ZIP directory entry.");
            var flags = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(8));
            var method = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(10));
            if ((flags & 0x41) != 0 || method is not (0 or 8)) throw new InvalidDataException("Encrypted or unsupported ZIP compression method.");
            var nameLength = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(28));
            var extra = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(30));
            var comment = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(32));
            if (nameLength is 0 or > 1024) throw new InvalidDataException("Oversized ZIP entry name.");
            consumed += 46L + nameLength + extra + comment;
            if (consumed > bytes) throw new InvalidDataException("ZIP directory entry exceeds bounds.");
            file.Seek(nameLength + extra + comment, SeekOrigin.Current);
        }
        if (consumed != bytes) throw new InvalidDataException("ZIP directory count does not match its size.");
    }

    internal static ZipMember[] Inspect(ZipArchive zip, CancellationToken token)
    {
        if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("Archive exceeds 10,000 entries.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var results = new List<ZipMember>(); long total = 0;
        for (var index = 0; index < zip.Entries.Count; index++) {
            token.ThrowIfCancellationRequested(); var entry = zip.Entries[index]; var directory = entry.FullName.EndsWith('/');
            var name = SafeName(entry.FullName);
            var unixType = (entry.ExternalAttributes >> 16) & 0xf000;
            if (unixType is not (0 or 0x8000 or 0x4000) || (entry.ExternalAttributes & 0x400) != 0) throw new InvalidDataException("Links and special files are not supported.");
            if (!names.Add(name)) throw new InvalidDataException("Duplicate or case-colliding archive paths are not supported.");
            if (entry.Length > MaxExtractedBytes || entry.Length < 0 || entry.CompressedLength < 0 || entry.Length > Math.Max(1, entry.CompressedLength) * 200d) throw new InvalidDataException("Entry exceeds size or 200:1 compression-ratio limits.");
            total = checked(total + entry.Length); if (total > MaxExtractedBytes) throw new InvalidDataException("Archive exceeds the 1 GiB expanded-content budget.");
            if (!directory) { files.Add(name); results.Add(new(index, entry.FullName, entry.Length, entry.CompressedLength)); }
            else if (entry.Length != 0) throw new InvalidDataException("Directory entries must be empty.");
        }
        foreach (var name in names) {
            var parts = name.Split('/'); for (var i = 1; i < parts.Length; i++) if (files.Contains(string.Join('/', parts.Take(i)))) throw new InvalidDataException("A file conflicts with an archive directory.");
        }
        return results.ToArray();
    }
    internal static string SafeName(string name)
    {
        if (name.Length is 0 or > 240 || name.Contains('\\') || name.StartsWith('/') || name.Any(c => c < 32 || c is ':' or '<' or '>' or '"' or '|' or '?' or '*')) throw new InvalidDataException("Unsafe or unsupported archive path.");
        var normalized = name.TrimEnd('/'); var parts = normalized.Split('/');
        foreach (var part in parts) {
            var stem = part.Split('.')[0];
            if (part is "" or "." or ".." || part.EndsWith(' ') || part.EndsWith('.') || stem.Equals("CON", StringComparison.OrdinalIgnoreCase) || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) || stem.Equals("CONIN$", StringComparison.OrdinalIgnoreCase) || stem.Equals("CONOUT$", StringComparison.OrdinalIgnoreCase) || System.Text.RegularExpressions.Regex.IsMatch(stem, "^(COM|LPT)[0-9¹²³]$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))) throw new InvalidDataException("Unsafe or reserved archive path.");
        }
        return normalized;
    }
    public static Task<string> ExtractAsync(string path, IReadOnlyList<ZipMember> selection, string destination, IProgress<string>? progress = null, CancellationToken token = default)
        => ExtractFromStreamAsync(() => Open(path), selection, destination, progress, token);
    internal static async Task<string> ExtractFromStreamAsync(Func<Stream> open, IReadOnlyList<ZipMember> selection, string destination, IProgress<string>? progress, CancellationToken token) => await Task.Run(async () => {
        if (selection.Count is 0 or > MaxEntries) throw new ArgumentException("Select at least one archive entry.");
        var root = Path.GetFullPath(destination);
        for (var dir = new DirectoryInfo(root); dir is not null; dir = dir.Parent) if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Destination must not contain symbolic links or junctions.");
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Choose an existing destination folder.");
        using var file = open(); Preflight(file); file.Position = 0; using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var available = Inspect(zip, token).ToDictionary(e => e.Index);
        foreach (var member in selection) if (!available.TryGetValue(member.Index, out var actual) || actual != member) throw new InvalidDataException("Archive entries changed since inspection. Inspect it again.");
        if (selection.Select(e => e.Index).Distinct().Count() != selection.Count) throw new ArgumentException("Duplicate entry selection.");
        var staging = Path.Combine(root, ".rapid-extract-" + Guid.NewGuid().ToString("N"));
        var final = Path.Combine(root, "Rapid-extracted-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try {
            var buffer = new byte[65536]; long written = 0;
            foreach (var member in selection) {
                token.ThrowIfCancellationRequested(); progress?.Report("Extracting " + member.Name);
                var entry = zip.Entries[member.Index]; var target = Path.Combine(staging, SafeName(member.Name).Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using var input = entry.Open(); await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, true);
                long entryBytes = 0; uint crc = 0xffffffff;
                while (true) {
                    var count = await input.ReadAsync(buffer, token); if (count == 0) break;
                    entryBytes += count; written += count;
                    if (entryBytes > member.Length || written > MaxExtractedBytes) throw new InvalidDataException("Expanded size exceeds the declared size or budget.");
                    for (var i = 0; i < count; i++) crc = CrcTable[(crc ^ buffer[i]) & 0xff] ^ (crc >> 8);
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                }
                if (entryBytes != member.Length || ~crc != entry.Crc32) throw new InvalidDataException("Entry size or CRC does not match. No extraction published.");
            }
            token.ThrowIfCancellationRequested(); Directory.Move(staging, final); return final;
        } finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }, token);
    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(value => { var crc = (uint)value; for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1; return crc; }).ToArray();
}
