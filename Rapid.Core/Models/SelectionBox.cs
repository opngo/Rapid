namespace Rapid.Core;

/// <summary>Device-independent marquee geometry, normalized for every drag direction.</summary>
public readonly record struct SelectionBox(double X, double Y, double Width, double Height)
{
    public static SelectionBox Between(double ax, double ay, double bx, double by) =>
        new(Math.Min(ax, bx), Math.Min(ay, by), Math.Max(1, Math.Abs(bx - ax)), Math.Max(1, Math.Abs(by - ay)));
    public bool Intersects(SelectionBox other) => Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0
        && X < other.X + other.Width && X + Width > other.X && Y < other.Y + other.Height && Y + Height > other.Y;
}
