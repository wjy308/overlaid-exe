using Overlaid.Core.Models;

namespace Overlaid.Core.Services;

public sealed class ReadingGuard
{
    private readonly Dictionary<Guid, MetricReading> _lastAccepted = [];

    public bool TryAccept(CaptureRegion region, MetricReading candidate)
    {
        if (candidate.Confidence < region.MinimumConfidence ||
            candidate.Value < region.MinimumValue ||
            candidate.Value > region.MaximumValue)
        {
            return false;
        }

        if (region.MaximumChangePerSecond > 0m &&
            _lastAccepted.TryGetValue(region.Id, out var previous))
        {
            var elapsedSeconds = (decimal)(candidate.CapturedAt - previous.CapturedAt).TotalSeconds;
            if (elapsedSeconds > 0m)
            {
                var allowedChange = region.MaximumChangePerSecond * elapsedSeconds;
                if (Math.Abs(candidate.Value - previous.Value) > allowedChange)
                {
                    return false;
                }
            }
        }

        _lastAccepted[region.Id] = candidate;
        return true;
    }

    public void Reset() => _lastAccepted.Clear();
}
