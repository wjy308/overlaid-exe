namespace Overlaid.Core.Models;

public readonly record struct MechanicAlert(
    Guid RuleId,
    string RuleName,
    string Message,
    string AccentColor,
    MetricReading Reading);
