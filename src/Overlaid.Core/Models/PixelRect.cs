namespace Overlaid.Core.Models;

public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => checked(X + Width);

    public int Bottom => checked(Y + Height);

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Contains(PixelRect other) =>
        !IsEmpty &&
        !other.IsEmpty &&
        other.X >= X &&
        other.Y >= Y &&
        other.Right <= Right &&
        other.Bottom <= Bottom;

    public bool Intersects(PixelRect other) =>
        !IsEmpty &&
        !other.IsEmpty &&
        X < other.Right &&
        Right > other.X &&
        Y < other.Bottom &&
        Bottom > other.Y;
}
