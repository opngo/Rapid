using System.Globalization;
using Rapid.Core;
namespace Rapid.Cli;

internal sealed record JobView(string Id, string Name, DownloadStatus Status, long Done, long? Total, double Speed, double? Fraction, string? Error);
internal sealed record SessionView(string Id, string Mode, JobView[] Jobs, string Note);

/// <summary>ASCII-only rendering. Untrusted filenames/errors can never inject terminal controls.</summary>
internal sealed class TerminalUi(CliOptions options)
{
    private readonly bool _interactive = !options.Plain && !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("TERM") != "dumb";
    private readonly bool _color = !options.NoColor && !options.Plain && !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null && Environment.GetEnvironmentVariable("TERM") != "dumb";
    private int _lines;
    private long _lastPlain;
    private bool _started;
    public static string Safe(string? value) => string.Concat((value ?? "").Select(c => c is >= ' ' and <= '~' ? c : '?'));
    internal static string[] Ghost => [
        "    _     _    ",
        "  _/ \\___/ \\_  ",
        " / .:::::::. \\ ",
        "_| :||:||:: |_",
        "\\  :||:||::  /",
        " | .:++++:. | ",
        " |/ \\_/ \\_/| ",
        "    . . .     "
    ];
    internal static string[] Wordmark()
    {
        string[][] glyphs = [
            ["#### ", "#   #", "#### ", "# #  ", "#  ##"],
            [" ### ", "#   #", "#####", "#   #", "#   #"],
            ["#### ", "#   #", "#### ", "#    ", "#    "],
            ["#####", "  #  ", "  #  ", "  #  ", "#####"],
            ["#### ", "#   #", "#   #", "#   #", "#### "]
        ];
        var width = 58; var canvas = Enumerable.Range(0, 7).Select(_ => Enumerable.Repeat(' ', width + 2).ToArray()).ToArray();
        for (var g = 0; g < glyphs.Length; g++) for (var y = 0; y < 5; y++) for (var x = 0; x < 5; x++)
            if (glyphs[g][y][x] == '#') for (var dx = 0; dx < 2; dx++) canvas[y + 1][g * 12 + x * 2 + dx + 1] = '.';
        for (var g = 0; g < glyphs.Length; g++) for (var y = 0; y < 5; y++) for (var x = 0; x < 5; x++)
            if (glyphs[g][y][x] == '#') { canvas[y][g * 12 + x * 2] = '#'; canvas[y][g * 12 + x * 2 + 1] = '+'; }
        return canvas.Select(row => new string(row).TrimEnd()).ToArray();
    }
    private static int Width { get { try { var width = Console.WindowWidth; return width <= 0 ? 80 : Math.Max(20, Math.Min(width - 1, 140)); } catch { return 80; } } }
    public void Banner(bool force = false)
    {
        if (_started) return; _started = true;
        if (!_interactive && !force) { Console.WriteLine("rapid / headless engine / 1.6.9"); return; }
        var width = Width;
        if (width >= 78) {
            var letters = Wordmark(); var ghost = Ghost;
            for (var i = 0; i < Math.Max(letters.Length, ghost.Length); i++)
                Line((i < letters.Length ? letters[i] : "").PadRight(61) + (i < ghost.Length ? ghost[i] : ""));
        } else {
            Line("rapid // headless engine");
            foreach (var line in Ghost) Line(line);
        }
        Line("  1.6.9  /  same engine. no window. little ghost.");
        Line("");
    }
    private void Line(string value)
    {
        value = Safe(value); if (value.Length > Width) value = value[..Math.Max(0, Width - 3)] + "...";
        Console.WriteLine(_color ? "\x1b[38;5;114m" + value + "\x1b[0m" : value);
    }
    public void Draw(SessionView view, bool final = false)
    {
        Banner();
        if (!_interactive && !final && Environment.TickCount64 - _lastPlain < 2000) return;
        _lastPlain = Environment.TickCount64;
        var width = Width; var lines = new List<string>();
        lines.Add("+" + new string('-', Math.Max(1, width - 2)) + "+");
        lines.Add("  " + view.Mode + " / session " + view.Id);
        var complete = view.Jobs.Count(j => j.Status == DownloadStatus.Complete); var failed = view.Jobs.Count(j => j.Status == DownloadStatus.Failed);
        lines.Add($"  {complete}/{view.Jobs.Length} saved | {failed} failed | {Bytes((long)view.Jobs.Sum(j => j.Speed))}/s");
        lines.Add("  " + Safe(view.Note));
        var visible = view.Jobs.OrderBy(j => j.Status is DownloadStatus.Downloading or DownloadStatus.Queued ? 0 : 1).Take(4).ToArray();
        foreach (var job in visible) {
            lines.Add("  " + Safe(job.Name));
            var barSize = Math.Clamp(width - 37, 8, 32);
            var f = job.Status == DownloadStatus.Complete ? 1 : job.Fraction ?? (job.Total is > 0 ? (double)job.Done / job.Total.Value : (double?)null);
            var fraction = f is { } v && double.IsFinite(v) ? Math.Clamp(v, 0, 1) : (double?)null;
            var full = fraction is { } amount ? (int)(amount * barSize) : 0;
            var bar = fraction is null ? new string('.', barSize) : new string('#', full) + new string('-', barSize - full);
            var percent = fraction is { } number ? (number * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%" : "  ? %";
            lines.Add($"  [{bar}] {percent,6} {Bytes((long)job.Speed)}/s");
            var eta = job.Total is > 0 && job.Speed > 0 && job.Total.Value > job.Done ? TimeSpan.FromSeconds(Math.Min(86400 * 99, (job.Total.Value - job.Done) / job.Speed)).ToString(@"hh\:mm\:ss") : "--:--:--";
            lines.Add($"  {job.Status} | {Bytes(job.Done)}/{(job.Total is { } total ? Bytes(total) : "?")} | ETA {eta}");
            if (job.Error is not null) lines.Add("  ! " + Safe(job.Error));
        }
        if (view.Jobs.Length > visible.Length) lines.Add($"  + {view.Jobs.Length - visible.Length} other jobs; rapid list --json for all");
        lines.Add(final ? "  owner stopped / jobs retained in rapid" : "  Ctrl+C pauses safely / app can observe these jobs");
        lines.Add("+" + new string('-', Math.Max(1, width - 2)) + "+");
        if (_interactive && _lines > 0) Console.Write($"\x1b[{_lines}F");
        var paint = Math.Max(lines.Count, _lines);
        for (var n = 0; n < paint; n++) {
            if (_interactive) Console.Write("\x1b[2K");
            var text = n < lines.Count ? Safe(lines[n]) : "";
            if (text.Length > width) text = text[..Math.Max(0, width - 3)] + "...";
            Console.WriteLine(_color ? "\x1b[38;5;114m" + text + "\x1b[0m" : text);
        }
        _lines = paint;
    }
    private static string Bytes(long value) => DownloadItem.FormatBytes(Math.Max(0, value));
}
