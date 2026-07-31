namespace Overlaid.Core.Models;

public readonly record struct MetricReading(
    Guid RegionId,
    decimal Value,
    string RawText,
    float Confidence,
    DateTimeOffset CapturedAt);
