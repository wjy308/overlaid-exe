using Overlaid.Core.Models;
using Overlaid.Core.Services;
using System.Globalization;

var tests = new (string Name, Action Run)[]
{
    ("OCR 퍼센트 파싱", ParsePercent),
    ("OCR 분수 퍼센트 파싱", ParseFractionPercent),
    ("OCR 타이머 파싱", ParseDuration),
    ("OCR 혼동 문자 정규화", NormalizeConfusedCharacters),
    ("임계값 교차 및 연속 확인", TriggerAfterCrossingAndConfirmation),
    ("일회성 규칙", DoNotRepeatOneShotRule),
    ("반복 규칙과 재알림 대기시간", RepeatRuleAfterLeavingCondition),
    ("비정상 값 필터링", RejectImplausibleReading),
    ("설정 JSON 왕복", RoundTripSettings),
    ("프로필 검증", ValidateProfile)
};

var failures = new List<string>();
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS  {test.Name}");
    }
    catch (Exception exception)
    {
        failures.Add($"{test.Name}: {exception.Message}");
        Console.WriteLine($"FAIL  {test.Name}");
    }
}

Console.WriteLine();
Console.WriteLine($"{tests.Length - failures.Count}/{tests.Length} tests passed.");

if (failures.Count > 0)
{
    Console.WriteLine(string.Join(Environment.NewLine, failures));
    return 1;
}

return 0;

static void ParsePercent()
{
    Assert.True(OcrTextParser.TryParse(" 87.5% \n", MetricFormat.Percent, out var value, out _));
    Assert.Equal(87.5m, value);
}

static void ParseFractionPercent()
{
    Assert.True(OcrTextParser.TryParse("250 / 500", MetricFormat.Percent, out var value, out _));
    Assert.Equal(50m, value);
}

static void ParseDuration()
{
    Assert.True(OcrTextParser.TryParse("01:23:45", MetricFormat.Duration, out var value, out _));
    Assert.Equal(5_025m, value);
}

static void NormalizeConfusedCharacters()
{
    Assert.Equal("10:01", OcrTextParser.Normalize("IO：Ol"));
}

static void TriggerAfterCrossingAndConfirmation()
{
    var regionId = Guid.NewGuid();
    var rule = new MechanicRule
    {
        RegionId = regionId,
        Threshold = 50m,
        RequiredConfirmations = 2,
        RequireCrossing = true
    };

    var engine = new MechanicEngine([rule]);
    var start = DateTimeOffset.UtcNow;

    Assert.Empty(engine.Evaluate(Read(regionId, 49m, start)));
    Assert.Empty(engine.Evaluate(Read(regionId, 51m, start.AddMilliseconds(100))));
    Assert.Empty(engine.Evaluate(Read(regionId, 49m, start.AddMilliseconds(200))));

    var alerts = engine.Evaluate(Read(regionId, 48m, start.AddMilliseconds(300)));
    Assert.Equal(1, alerts.Count);
    Assert.Equal(rule.Id, alerts[0].RuleId);
}

static void DoNotRepeatOneShotRule()
{
    var regionId = Guid.NewGuid();
    var rule = new MechanicRule
    {
        RegionId = regionId,
        Threshold = 50m,
        RequiredConfirmations = 1,
        RequireCrossing = false,
        Repeatable = false
    };

    var engine = new MechanicEngine([rule]);
    var start = DateTimeOffset.UtcNow;

    Assert.Equal(1, engine.Evaluate(Read(regionId, 40m, start)).Count);
    Assert.Empty(engine.Evaluate(Read(regionId, 60m, start.AddSeconds(1))));
    Assert.Empty(engine.Evaluate(Read(regionId, 40m, start.AddSeconds(2))));
}

static void RepeatRuleAfterLeavingCondition()
{
    var regionId = Guid.NewGuid();
    var rule = new MechanicRule
    {
        RegionId = regionId,
        Threshold = 50m,
        RequiredConfirmations = 1,
        RequireCrossing = false,
        Repeatable = true,
        CooldownMilliseconds = 2_000
    };

    var engine = new MechanicEngine([rule]);
    var start = DateTimeOffset.UtcNow;

    Assert.Equal(1, engine.Evaluate(Read(regionId, 40m, start)).Count);
    Assert.Empty(engine.Evaluate(Read(regionId, 60m, start.AddMilliseconds(500))));
    Assert.Empty(engine.Evaluate(Read(regionId, 40m, start.AddSeconds(1))));
    Assert.Empty(engine.Evaluate(Read(regionId, 60m, start.AddMilliseconds(1_500))));
    Assert.Equal(1, engine.Evaluate(Read(regionId, 40m, start.AddSeconds(2))).Count);
}

static void RejectImplausibleReading()
{
    var region = new CaptureRegion
    {
        Enabled = true,
        MinimumValue = 0m,
        MaximumValue = 100m,
        MinimumConfidence = 0.5f,
        MaximumChangePerSecond = 5m
    };

    var guard = new ReadingGuard();
    var start = DateTimeOffset.UtcNow;

    Assert.True(guard.TryAccept(region, Read(region.Id, 90m, start, 0.9f)));
    Assert.False(guard.TryAccept(region, Read(region.Id, 20m, start.AddSeconds(1), 0.9f)));
    Assert.False(guard.TryAccept(region, Read(region.Id, 89m, start.AddSeconds(2), 0.2f)));
    Assert.True(guard.TryAccept(region, Read(region.Id, 85m, start.AddSeconds(2), 0.9f)));
}

static void RoundTripSettings()
{
    var settings = DefaultSettingsFactory.Create();
    var json = SettingsJson.Serialize(settings);
    var restored = SettingsJson.Deserialize(json);

    Assert.Equal(settings.ActiveProfileId, restored.ActiveProfileId);
    Assert.Equal(1, restored.Profiles.Count);
    Assert.Equal(2, restored.Profiles[0].Regions.Count);
    Assert.Equal(MetricFormat.Duration, restored.Profiles[0].Regions[1].Format);
}

static void ValidateProfile()
{
    var profile = DefaultSettingsFactory.Create().Profiles[0];
    Assert.Empty(ProfileValidator.Validate(profile));

    profile.Regions[0].Enabled = true;
    var errors = ProfileValidator.Validate(profile);
    Assert.True(errors.Count > 0);

    profile.Regions[0].MinimumConfidence = 2f;
    Assert.True(ProfileValidator.Validate(profile).Count > errors.Count);
}

static MetricReading Read(
    Guid regionId,
    decimal value,
    DateTimeOffset at,
    float confidence = 0.9f) =>
    new(regionId, value, value.ToString(CultureInfo.InvariantCulture), confidence, at);

internal static class Assert
{
    public static void True(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Expected true.");
        }
    }

    public static void False(bool condition) => True(!condition);

    public static void Empty<T>(IReadOnlyCollection<T> values)
    {
        if (values.Count != 0)
        {
            throw new InvalidOperationException($"Expected empty collection, got {values.Count}.");
        }
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
        }
    }
}
