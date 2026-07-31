namespace Overlaid.Core.Models;

public static class CaptureLimits
{
    public const int MaximumWidth = 1_600;
    public const int MaximumHeight = 500;
    public const long MaximumPixels = 300_000;

    public static bool IsSupported(PixelRect bounds) =>
        !bounds.IsEmpty &&
        bounds.Width <= MaximumWidth &&
        bounds.Height <= MaximumHeight &&
        (long)bounds.Width * bounds.Height <= MaximumPixels;
}
