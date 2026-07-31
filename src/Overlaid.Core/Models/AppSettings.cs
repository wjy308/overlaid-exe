namespace Overlaid.Core.Models;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    public Guid? ActiveProfileId { get; set; }

    public List<RaidProfile> Profiles { get; set; } = [];

    public int OverlayDurationMilliseconds { get; set; } = 3_500;

    public double OverlayLeft { get; set; } = 40;

    public double OverlayTop { get; set; } = 100;

    public bool LowImpactMode { get; set; } = true;
}
