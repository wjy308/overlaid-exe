namespace Overlaid.Core.Models;

public sealed class MechanicRule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "새 기믹";

    public bool Enabled { get; set; } = true;

    public Guid RegionId { get; set; }

    public ThresholdDirection Direction { get; set; } = ThresholdDirection.AtOrBelow;

    public decimal Threshold { get; set; }

    public decimal Tolerance { get; set; } = 0.1m;

    public int RequiredConfirmations { get; set; } = 2;

    public bool RequireCrossing { get; set; } = true;

    public bool Repeatable { get; set; }

    public int CooldownMilliseconds { get; set; } = 10_000;

    public string Message { get; set; } = "기믹 준비";

    public string AccentColor { get; set; } = "#FF7A45";

    public override string ToString() => Name;
}
