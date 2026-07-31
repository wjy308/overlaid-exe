namespace Overlaid.Core.Models;

public enum ThresholdMode
{
    Otsu,
    Fixed,
    None
}

public sealed class ImageProcessingOptions
{
    public int Scale { get; set; } = 3;

    public ThresholdMode ThresholdMode { get; set; } = ThresholdMode.Otsu;

    public byte FixedThreshold { get; set; } = 150;

    public bool Invert { get; set; }

    public int BorderPixels { get; set; } = 8;
}
