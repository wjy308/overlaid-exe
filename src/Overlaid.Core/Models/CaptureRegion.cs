namespace Overlaid.Core.Models;

public sealed class CaptureRegion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "새 인식 영역";

    public bool Enabled { get; set; }

    public MetricFormat Format { get; set; } = MetricFormat.Percent;

    public PixelRect Bounds { get; set; }

    public int IntervalMilliseconds { get; set; } = 250;

    public float MinimumConfidence { get; set; } = 0.45f;

    public decimal MinimumValue { get; set; } = 0m;

    public decimal MaximumValue { get; set; } = 100m;

    public decimal MaximumChangePerSecond { get; set; }

    public ImageProcessingOptions Processing { get; set; } = new();

    public override string ToString() => Name;
}
