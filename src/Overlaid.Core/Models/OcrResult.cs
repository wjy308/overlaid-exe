namespace Overlaid.Core.Models;

public readonly record struct OcrResult(
    string Text,
    float Confidence,
    DateTimeOffset CapturedAt);
