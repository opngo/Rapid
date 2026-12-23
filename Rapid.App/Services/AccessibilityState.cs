using System.Runtime.InteropServices;

namespace Rapid.App.Services;

/// <summary>Query high contrast without depending on an optional WinRT event service.</summary>
internal static class AccessibilityState
{
    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrastInfo
    {
        public uint Size;
        public uint Flags;
        public nint DefaultScheme;
    }

    internal static bool IsHighContrast
    {
        get {
            if (!OperatingSystem.IsWindows()) return false;
            var info = new HighContrastInfo { Size = (uint)Marshal.SizeOf<HighContrastInfo>() };
            return SystemParametersInfo(0x0042, info.Size, ref info, 0) && (info.Flags & 1) != 0;
        }
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint size, ref HighContrastInfo info, uint flags);
}
