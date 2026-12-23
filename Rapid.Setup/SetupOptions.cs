namespace Rapid.Setup;
internal sealed record SetupOptions(bool Silent, bool Uninstall, bool DeleteData)
{
    internal static SetupOptions Parse(IEnumerable<string> arguments)
    {
        var args = arguments.ToArray();
        foreach (var arg in args)
            if (!new[] { "/S", "--uninstall", "/DELETESETTINGS" }.Contains(arg, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Unsupported setup argument: " + arg);
        var result = new SetupOptions(args.Contains("/S", StringComparer.OrdinalIgnoreCase), args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase), args.Contains("/DELETESETTINGS", StringComparer.OrdinalIgnoreCase));
        if (result.DeleteData && !result.Uninstall) throw new ArgumentException("/DELETESETTINGS requires --uninstall.");
        return result;
    }
}
