namespace Rapid.Core;

/// <summary>Contrast guard independent of OS backdrop availability and activation fallback.</summary>
public readonly record struct WindowSurfacePolicy(byte Alpha, byte Tone)
{
    public static WindowSurfacePolicy For(bool light, bool material, bool active)
        => new(material && active ? (byte)200 : (byte)255, light ? (byte)243 : (byte)32);
}
