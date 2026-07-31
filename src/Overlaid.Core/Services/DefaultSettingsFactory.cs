using Overlaid.Core.Models;

namespace Overlaid.Core.Services;

public static class DefaultSettingsFactory
{
    public static AppSettings Create()
    {
        var healthRegion = new CaptureRegion
        {
            Name = "보스 체력",
            Format = MetricFormat.Percent,
            IntervalMilliseconds = 200,
            MinimumValue = 0m,
            MaximumValue = 100m,
            Processing = new ImageProcessingOptions
            {
                Scale = 3,
                ThresholdMode = ThresholdMode.Otsu
            }
        };

        var timerRegion = new CaptureRegion
        {
            Name = "레이드 시간",
            Format = MetricFormat.Duration,
            IntervalMilliseconds = 500,
            MinimumValue = 0m,
            MaximumValue = 86_400m,
            Processing = new ImageProcessingOptions
            {
                Scale = 3,
                ThresholdMode = ThresholdMode.Otsu
            }
        };

        var profile = new RaidProfile
        {
            Name = "기본 레이드",
            Regions = [healthRegion, timerRegion],
            Rules =
            [
                new MechanicRule
                {
                    Name = "체력 50% 기믹",
                    RegionId = healthRegion.Id,
                    Direction = ThresholdDirection.AtOrBelow,
                    Threshold = 50m,
                    Message = "곧 체력 50% 기믹입니다"
                },
                new MechanicRule
                {
                    Name = "경과 시간 5분 기믹",
                    RegionId = timerRegion.Id,
                    Direction = ThresholdDirection.AtOrAbove,
                    Threshold = 300m,
                    Message = "전투 경과 5분 기믹을 준비하세요"
                }
            ]
        };

        return new AppSettings
        {
            ActiveProfileId = profile.Id,
            Profiles = [profile]
        };
    }
}
