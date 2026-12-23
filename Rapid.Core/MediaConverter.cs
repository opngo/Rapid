using System.Diagnostics;
using System.Globalization;

namespace Rapid.Core;

/// <summary>What a finished file can be turned into.</summary>
public enum ConversionTarget
{
    /// <summary>Audio only, re-encoded to MP3.</summary>
    Mp3,

    /// <summary>H.264 and AAC in MP4, which is the format everything plays.</summary>
    Mp4,

    /// <summary>
    /// The same streams rewrapped into MP4 without re-encoding. Near instant and lossless
    /// when the codecs already suit the container, and it simply fails when they do not.
    /// </summary>
    Mp4Remux, MkvRemux, Webm, M4a, Flac, Wav, Opus, Png, Jpeg, Webp, Bmp, Tiff, Zip, Gzip, Gunzip,
}

/// <summary>
/// Converts a downloaded file with ffmpeg.
///
/// Separate from <see cref="StreamDownloader"/> even though both drive ffmpeg: that one
/// fetches a stream from the network, this one rewrites a file already on disk, and the
/// only thing they share is the executable.
/// </summary>
public sealed class MediaConverter(string? ffmpegPath = null)
{
    private readonly string _ffmpeg = ffmpegPath ?? "ffmpeg";

    public static string ExtensionFor(ConversionTarget target) => target switch {
        ConversionTarget.Mp3 => ".mp3", ConversionTarget.M4a => ".m4a", ConversionTarget.Flac => ".flac",
        ConversionTarget.Wav => ".wav", ConversionTarget.Opus => ".opus", ConversionTarget.Webm => ".webm",
        ConversionTarget.MkvRemux => ".mkv", ConversionTarget.Png => ".png", ConversionTarget.Jpeg => ".jpg",
        ConversionTarget.Webp => ".webp", ConversionTarget.Bmp => ".bmp", ConversionTarget.Tiff => ".tiff",
        ConversionTarget.Zip => ".zip", ConversionTarget.Gzip => ".gz", ConversionTarget.Gunzip => "",
        _ => ".mp4"
    };
    public static string DescribeTarget(ConversionTarget target) => target switch {
        ConversionTarget.Mp3 => "MP3 audio", ConversionTarget.Mp4 => "MP4 video (H.264/AAC)",
        ConversionTarget.Mp4Remux => "MP4 without re-encoding", ConversionTarget.MkvRemux => "MKV without re-encoding",
        ConversionTarget.Webm => "WebM video (VP9/Opus)", ConversionTarget.M4a => "M4A audio (AAC)",
        ConversionTarget.Flac => "FLAC lossless audio", ConversionTarget.Wav => "WAV audio", ConversionTarget.Opus => "Opus audio",
        ConversionTarget.Png => "PNG image", ConversionTarget.Jpeg => "JPEG image (no transparency)",
        ConversionTarget.Webp => "WebP image", ConversionTarget.Bmp => "BMP image", ConversionTarget.Tiff => "TIFF image",
        ConversionTarget.Zip => "ZIP archive", ConversionTarget.Gzip => "GZip compressed file", ConversionTarget.Gunzip => "Decompress GZip",
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };
    public static IReadOnlyList<string> EncodingArguments(ConversionTarget target) => target switch {
        ConversionTarget.Mp3 => ["-vn", "-c:a", "libmp3lame", "-q:a", "2"],
        ConversionTarget.M4a => ["-vn", "-c:a", "aac", "-b:a", "192k"],
        ConversionTarget.Flac => ["-vn", "-c:a", "flac"], ConversionTarget.Wav => ["-vn", "-c:a", "pcm_s16le"],
        ConversionTarget.Opus => ["-vn", "-c:a", "libopus", "-b:a", "160k"],
        ConversionTarget.Mp4 => ["-c:v", "libx264", "-preset", "medium", "-crf", "23", "-c:a", "aac", "-b:a", "192k"],
        ConversionTarget.Webm => ["-c:v", "libvpx-vp9", "-crf", "32", "-b:v", "0", "-c:a", "libopus"],
        ConversionTarget.Mp4Remux => ["-c", "copy", "-movflags", "+faststart"], ConversionTarget.MkvRemux => ["-c", "copy"],
        ConversionTarget.Png => ["-frames:v", "1", "-c:v", "png"], ConversionTarget.Jpeg => ["-frames:v", "1", "-c:v", "mjpeg", "-q:v", "2"],
        ConversionTarget.Webp => ["-frames:v", "1", "-c:v", "libwebp"], ConversionTarget.Bmp => ["-frames:v", "1", "-c:v", "bmp"],
        ConversionTarget.Tiff => ["-frames:v", "1", "-c:v", "tiff"],
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    /// <summary>
    /// Converts <paramref name="input"/> and returns the path written.
    ///
    /// The output never overwrites the input, even when the extension matches, because a
    /// failed conversion that has already truncated the original is unrecoverable.
    /// </summary>
    public async Task<string> ConvertAsync(
        string input,
        ConversionTarget target,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (!File.Exists(input))
            throw new FileNotFoundException("Nothing to convert.", input);

        var output = UniquePath(input, target);
        var completed = false; var ownsOutput = false;
        try {
        // Reserve a distinct output. Never overwrite the input or another conversion.
        using (var reserved = new FileStream(output, FileMode.CreateNew, FileAccess.Write)) { ownsOutput = true; }
        if (!ConversionCatalog.RequiresFfmpeg(target)) {
            await Task.Run(async () => {
                await using var source = File.OpenRead(input);
                await using var destination = File.Create(output);
                if (target == ConversionTarget.Zip) {
                    using var archive = new System.IO.Compression.ZipArchive(destination, System.IO.Compression.ZipArchiveMode.Create, true);
                    var entry = archive.CreateEntry(Path.GetFileName(input)); await using var stream = entry.Open(); await source.CopyToAsync(stream, ct);
                } else if (target == ConversionTarget.Gzip) {
                    await using var stream = new System.IO.Compression.GZipStream(destination, System.IO.Compression.CompressionLevel.Optimal, true); await source.CopyToAsync(stream, ct);
                } else {
                    await using var stream = new System.IO.Compression.GZipStream(source, System.IO.Compression.CompressionMode.Decompress); await stream.CopyToAsync(destination, ct);
                }
            }, ct).ConfigureAwait(false);
            completed = true; progress?.Report(1); return output;
        }
        var duration = await DurationAsync(input, ct).ConfigureAwait(false);

        var arguments = new List<string>
        {
            "-hide_banner", "-nostdin", "-y",
            "-i", input,
        };

        arguments.AddRange(EncodingArguments(target));
        arguments.AddRange(["-threads", "2", "-filter_threads", "1"]);

        arguments.AddRange(["-progress", "pipe:1", output]);

        var startInfo = new ProcessStartInfo(_ffmpeg)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start ffmpeg.");

        // Drained on a separate task: ffmpeg writes a lot to stderr, and a full pipe buffer
        // deadlocks the process rather than failing visibly.
        var errors = process.StandardError.ReadToEndAsync(ct);

        try {
        await using (ct.Register(() => Kill(process)))
        {
            while (await process.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
            {
                if (duration > 0 && line.StartsWith("out_time_us=", StringComparison.Ordinal)
                    && long.TryParse(line["out_time_us=".Length..], out var microseconds))
                {
                    progress?.Report(Math.Clamp(microseconds / 1_000_000d / duration, 0, 1));
                }
            }

            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }

        } catch (OperationCanceledException) {
            Kill(process);
            try { await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false); } catch (InvalidOperationException) { }
            throw;
        }
        if (process.ExitCode != 0)
        {
            TryDelete(output);

            var message = (await errors.ConfigureAwait(false)).Trim();
            var lastLine = message.Split('\n').LastOrDefault()?.Trim();

            throw new InvalidOperationException(
                $"ffmpeg could not convert this file. {lastLine}");
        }

        completed = true;
        progress?.Report(1);
        return output;
        } finally { if (ownsOutput && !completed) TryDelete(output); }
    }

    /// <summary>Reads the duration so progress means something. Zero when ffmpeg cannot say.</summary>
    private async Task<double> DurationAsync(string input, CancellationToken ct)
    {
        try
        {
            var startInfo = new ProcessStartInfo(_ffmpeg)
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };

            foreach (var argument in new[] { "-hide_banner", "-i", input })
                startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo);
            if (process is null)
                return 0;

            using var registration = ct.Register(() => Kill(process));
            var output = process.StandardOutput.ReadToEndAsync(ct);
            var text = await process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
            await process.WaitForExitAsync(ct).ConfigureAwait(false);

            await output.ConfigureAwait(false);
            // "  Duration: 00:04:13.37, start: ..."
            var marker = text.IndexOf("Duration:", StringComparison.Ordinal);
            if (marker < 0)
                return 0;

            var value = text[(marker + 9)..].Split(',')[0].Trim();

            return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var parsed)
                ? parsed.TotalSeconds
                : 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            return 0;
        }
    }

    private static string UniquePath(string input, ConversionTarget target)
    {
        var directory = Path.GetDirectoryName(input) ?? ".";
        var name = Path.GetFileNameWithoutExtension(input);
        var extension = ExtensionFor(target);
        if (target == ConversionTarget.Gunzip) { extension = Path.GetExtension(name); name = Path.GetFileNameWithoutExtension(name); }

        if (target is ConversionTarget.Gzip or ConversionTarget.Zip) name = Path.GetFileName(input);
        var candidate = Path.Combine(directory, name + extension);
        var counter = 2;

        while (File.Exists(candidate))
            candidate = Path.Combine(directory, $"{name} ({counter++}){extension}");

        return candidate;
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // Already gone.
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* a half written output is not worth failing twice over */ }
    }
}
