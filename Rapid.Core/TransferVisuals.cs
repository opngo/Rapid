namespace Rapid.Core;
public static class TransferVisuals
{
    public static string Color(string? value, string fallback) => value is { Length: 7 } && value[0] == '#' && uint.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out _) ? value.ToUpperInvariant() : fallback;
    public static string SettingsColor(string? value, string fallback, bool allowSystem = false) =>
        allowSystem && string.Equals(value?.Trim(), "System", StringComparison.OrdinalIgnoreCase)
            ? "System" : Color(value?.Trim(), fallback);
    public static string ProgressColor(double percent, string start, string end)
    {
        var a = Convert.ToUInt32(Color(start, "#EF5350")[1..], 16); var b = Convert.ToUInt32(Color(end, "#66BB6A")[1..], 16);
        var t = Math.Clamp(double.IsFinite(percent) ? percent / 100 : 0, 0, 1);
        int Blend(int shift) => (int)Math.Round(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t);
        return $"#{Blend(16):X2}{Blend(8):X2}{Blend(0):X2}";
    }
}


/// <summary>Shared subtle-selection default and persisted opacity validation.</summary>
public static class SelectionHighlight
{
    public const double DefaultOpacity = .14;
    public static double ClampOpacity(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, .8) : DefaultOpacity;
}
