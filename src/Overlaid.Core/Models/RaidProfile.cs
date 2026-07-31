namespace Overlaid.Core.Models;

public sealed class RaidProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "새 레이드";

    public List<CaptureRegion> Regions { get; set; } = [];

    public List<MechanicRule> Rules { get; set; } = [];
}
