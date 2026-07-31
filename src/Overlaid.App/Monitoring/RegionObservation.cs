using Overlaid.Core.Models;

namespace Overlaid.App.Monitoring;

public readonly record struct RegionObservation(
    CaptureRegion Region,
    string RawText,
    float Confidence,
    decimal? ParsedValue,
    DateTimeOffset CapturedAt,
    bool Accepted);
