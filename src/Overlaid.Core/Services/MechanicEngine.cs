using Overlaid.Core.Models;

namespace Overlaid.Core.Services;

public sealed class MechanicEngine
{
    private readonly Dictionary<Guid, RuleState> _states = [];
    private IReadOnlyList<MechanicRule> _rules = [];

    public MechanicEngine(IEnumerable<MechanicRule>? rules = null)
    {
        SetRules(rules ?? []);
    }

    public void SetRules(IEnumerable<MechanicRule> rules)
    {
        _rules = rules.Where(rule => rule.Enabled).ToArray();
        _states.Clear();
    }

    public IReadOnlyList<MechanicAlert> Evaluate(MetricReading reading)
    {
        List<MechanicAlert>? alerts = null;

        foreach (var rule in _rules)
        {
            if (rule.RegionId != reading.RegionId)
            {
                continue;
            }

            if (!_states.TryGetValue(rule.Id, out var state))
            {
                state = new RuleState { Armed = !rule.RequireCrossing };
                _states.Add(rule.Id, state);
            }

            var matches = rule.Direction switch
            {
                ThresholdDirection.AtOrBelow => reading.Value <= rule.Threshold + rule.Tolerance,
                ThresholdDirection.AtOrAbove => reading.Value >= rule.Threshold - rule.Tolerance,
                _ => false
            };

            if (!matches)
            {
                state.Armed = true;
                state.ConsecutiveMatches = 0;
                continue;
            }

            if (!state.Armed || state.Fired && !rule.Repeatable)
            {
                continue;
            }

            state.ConsecutiveMatches++;
            if (state.ConsecutiveMatches < Math.Max(1, rule.RequiredConfirmations))
            {
                continue;
            }

            var cooldown = TimeSpan.FromMilliseconds(Math.Max(0, rule.CooldownMilliseconds));
            if (state.LastFiredAt is { } lastFiredAt &&
                reading.CapturedAt - lastFiredAt < cooldown)
            {
                continue;
            }

            state.Fired = true;
            state.Armed = false;
            state.ConsecutiveMatches = 0;
            state.LastFiredAt = reading.CapturedAt;

            alerts ??= [];
            alerts.Add(new MechanicAlert(
                rule.Id,
                rule.Name,
                rule.Message,
                rule.AccentColor,
                reading));
        }

        return alerts ?? [];
    }

    public void Reset() => _states.Clear();

    private sealed class RuleState
    {
        public bool Armed { get; set; }

        public bool Fired { get; set; }

        public int ConsecutiveMatches { get; set; }

        public DateTimeOffset? LastFiredAt { get; set; }
    }
}
