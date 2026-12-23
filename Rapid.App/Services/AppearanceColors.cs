using Windows.UI;

namespace Rapid.App.Services;

internal static class AppearanceColors
{
    public static Color Parse(string? value, Color fallback)
    {
        if (value is { Length: 7 } && value[0] == '#' && uint.TryParse(value[1..], System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var rgb))
            return Microsoft.UI.ColorHelper.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return fallback;
    }
}
