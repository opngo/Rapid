using System.Globalization;
namespace Rapid.Cli;

internal sealed class CliOptions
{
    public string Command { get; private set; } = "help";
    public List<string> Values { get; } = [];
    public string? Output { get; private set; }
    public string? DataDirectory { get; private set; }
    public string? Name { get; private set; }
    public string Extensions { get; private set; } = "jpg,png,pdf,zip";
    public int Connections { get; private set; } = 8;
    public int Jobs { get; private set; } = 4;
    public int Pages { get; private set; } = 20;
    public int Depth { get; private set; } = 2;
    public int Files { get; private set; } = 500;
    public long MaxBytes { get; private set; } = 100 * 1024 * 1024;
    public long? Limit { get; private set; }
    public bool Plain { get; private set; }
    public bool Json { get; private set; }
    public bool NoColor { get; private set; }
    public bool DryRun { get; private set; }
    public static CliOptions Parse(string[] args)
    {
        var value = new CliOptions();
        if (args.Length == 0 || args.Contains("--help")) return value;
        value.Command = args[0] switch { "-h" or "--help" => "help", "-v" or "--version" => "version", "add" => "get", _ => args[0] };
        if (value.Command is not ("get" or "mirror" or "discover" or "resume" or "list" or "watch" or "help" or "version" or "mascot")) throw new ArgumentException("Unknown command. Run rapid help.");
        var positional = false;
        var supplied = new HashSet<string>(StringComparer.Ordinal);
        for (var n = 1; n < args.Length; n++) {
            var option = args[n];
            if (option == "--") { positional = true; continue; }
            if (positional || !option.StartsWith('-')) { value.Values.Add(option); continue; }
            supplied.Add(option);
            string Next() => ++n < args.Length ? args[n] : throw new ArgumentException("Missing value for " + option);
            int Number(int min, int max) { if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < min || number > max) throw new ArgumentException($"{option} expects {min}–{max}."); return number; }
            switch (option) {
                case "-o": case "--output": value.Output = Path.GetFullPath(Next()); break;
                case "--data-dir": value.DataDirectory = Path.GetFullPath(Next()); break;
                case "--name": value.Name = Next(); break;
                case "-n": case "--connections": value.Connections = Number(1, 32); break;
                case "-j": case "--jobs": value.Jobs = Number(1, 16); break;
                case "--pages": value.Pages = Number(1, 100); break;
                case "--depth": value.Depth = Number(0, 4); break;
                case "--files": value.Files = Number(1, 2000); break;
                case "--max-mib": value.MaxBytes = Number(1, 4096) * 1024L * 1024; break;
                case "--limit-kib": value.Limit = Number(0, 1048576) * 1024L; break;
                case "--extensions": value.Extensions = Next(); break;
                case "--plain": value.Plain = true; break;
                case "--json": value.Json = true; break;
                case "--no-color": value.NoColor = true; break;
                case "--dry-run": value.DryRun = true; break;
                case "--help": value.Command = "help"; break;
                default: throw new ArgumentException("Unknown option: " + option);
            }
        }
        foreach (var option in supplied) {
            var allowed = option switch {
                "-o" or "--output" => value.Command is "get" or "mirror" or "discover" && !value.DryRun,
                "--name" or "-n" or "--connections" or "-j" or "--jobs" => value.Command == "get",
                "--extensions" or "--dry-run" => value.Command == "discover",
                "--pages" or "--depth" => value.Command is "mirror" or "discover",
                "--files" or "--max-mib" => value.Command is "mirror" or "discover" && !value.DryRun,
                "--limit-kib" => value.Command is "get" or "mirror" or "resume" || value.Command == "discover" && !value.DryRun,
                _ => true
            };
            if (!allowed) throw new ArgumentException(option + " is not supported by this command/mode.");
        }
        if (value.Command == "get" && value.Values.Count is < 1 or > 2000) throw new ArgumentException("get expects 1–2000 HTTP(S) URLs.");
        if (value.Command is "mirror" or "discover" or "resume" or "watch" && value.Values.Count != 1) throw new ArgumentException(value.Command + " expects one URL or session ID.");
        if (value.Command is "help" or "version" or "list" or "mascot" && value.Values.Count != 0) throw new ArgumentException(value.Command + " does not accept positional arguments.");
        if (value.Name is not null && (value.Command != "get" || value.Values.Count != 1 || value.Name != Rapid.Core.FilePaths.SafeName(value.Name) || value.Name.IndexOfAny(['/', '\\', ':']) >= 0 || value.Name.Any(char.IsControl))) throw new ArgumentException("--name requires one get URL and a safe filename, not a path.");
        if (value.DryRun && value.Command != "discover") throw new ArgumentException("--dry-run is only supported by discover.");
        if (value.Json && value.Command is not ("list" or "discover")) throw new ArgumentException("--json is supported by list and discover only.");
        if (value.Json && value.Command == "discover" && !value.DryRun) throw new ArgumentException("Use discover --dry-run --json for a machine-readable discovery result.");
        if (value.Command == "mirror" && value.Files < value.Pages) throw new ArgumentException("--files must be at least --pages.");
        if (value.Command == "discover" && (value.Pages > 50 || value.Depth > 3)) throw new ArgumentException("discover supports at most 50 pages and depth 3.");
        return value;
    }
    public static Uri PublicSeed(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !uri.IsDefaultPort || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0) throw new ArgumentException("Use a public HTTP(S) seed URL without credentials or a custom port.");
        return Rapid.Core.SiteExplorer.Normalize(uri) ?? throw new ArgumentException("Use a public HTTP(S) seed with a safe path, no credentials and a standard port.");
    }
    public static Uri DownloadUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0) throw new ArgumentException("get accepts HTTP(S) file URLs without embedded credentials.");
        return uri;
    }
}
