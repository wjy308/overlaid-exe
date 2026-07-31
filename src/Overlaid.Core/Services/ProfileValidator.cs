using Overlaid.Core.Models;

namespace Overlaid.Core.Services;

public static class ProfileValidator
{
    public static IReadOnlyList<string> Validate(RaidProfile profile)
    {
        var errors = new List<string>();
        var regionIds = new HashSet<Guid>();

        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            errors.Add("프로필 이름이 비어 있습니다.");
        }

        foreach (var region in profile.Regions)
        {
            if (!regionIds.Add(region.Id))
            {
                errors.Add($"중복된 인식 영역 ID가 있습니다: {region.Name}");
            }

            if (!region.Enabled)
            {
                continue;
            }

            if (region.Bounds.IsEmpty)
            {
                errors.Add($"'{region.Name}' 영역을 화면에서 지정해 주세요.");
            }
            else if (!CaptureLimits.IsSupported(region.Bounds))
            {
                errors.Add(
                    $"'{region.Name}' 영역이 너무 큽니다. 숫자 주변만 선택해 " +
                    $"{CaptureLimits.MaximumWidth}×{CaptureLimits.MaximumHeight}px, " +
                    $"{CaptureLimits.MaximumPixels:N0}픽셀 이하로 설정해 주세요.");
            }

            if (region.IntervalMilliseconds is < 100 or > 60_000)
            {
                errors.Add($"'{region.Name}' 인식 주기는 100~60000ms여야 합니다.");
            }

            if (region.Processing.Scale is < 1 or > 6)
            {
                errors.Add($"'{region.Name}' 확대 배율은 1~6이어야 합니다.");
            }

            if (region.MinimumValue > region.MaximumValue)
            {
                errors.Add($"'{region.Name}' 값 범위가 잘못되었습니다.");
            }

            if (region.MinimumConfidence is < 0f or > 1f)
            {
                errors.Add($"'{region.Name}' 최소 OCR 신뢰도는 0~1이어야 합니다.");
            }

            if (region.MaximumChangePerSecond < 0m)
            {
                errors.Add($"'{region.Name}' 초당 최대 변화량은 0 이상이어야 합니다.");
            }
        }

        foreach (var rule in profile.Rules.Where(rule => rule.Enabled))
        {
            if (!regionIds.Contains(rule.RegionId))
            {
                errors.Add($"'{rule.Name}' 기믹이 존재하지 않는 인식 영역을 참조합니다.");
            }

            if (rule.RequiredConfirmations is < 1 or > 10)
            {
                errors.Add($"'{rule.Name}' 확인 횟수는 1~10이어야 합니다.");
            }

            if (rule.Tolerance < 0m)
            {
                errors.Add($"'{rule.Name}' 허용 오차는 0 이상이어야 합니다.");
            }

            if (rule.CooldownMilliseconds is < 0 or > 86_400_000)
            {
                errors.Add($"'{rule.Name}' 재알림 대기시간은 0~86400000ms여야 합니다.");
            }
        }

        return errors;
    }
}
