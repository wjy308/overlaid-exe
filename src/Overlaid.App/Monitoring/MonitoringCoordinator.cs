using Overlaid.App.Capture;
using Overlaid.App.Ocr;
using Overlaid.Core.Models;
using Overlaid.Core.Services;
using System.IO;

namespace Overlaid.App.Monitoring;

public sealed class MonitoringCoordinator : IAsyncDisposable
{
    private readonly RaidProfile _profile;
    private readonly IRegionCaptureSource _captureSource;
    private readonly IOcrEngine _ocrEngine;
    private readonly MechanicEngine _mechanicEngine;
    private readonly bool _lowImpactMode;
    private readonly ReadingGuard _readingGuard = new();
    private readonly Dictionary<Guid, ulong> _fingerprints = [];
    private readonly Dictionary<Guid, OcrResult> _cachedOcr = [];
    private CancellationTokenSource? _cancellation;
    private Task? _worker;
    private bool _disposed;

    public MonitoringCoordinator(
        RaidProfile profile,
        IRegionCaptureSource captureSource,
        IOcrEngine ocrEngine,
        bool lowImpactMode)
    {
        _profile = profile;
        _captureSource = captureSource;
        _ocrEngine = ocrEngine;
        _mechanicEngine = new MechanicEngine(profile.Rules);
        _lowImpactMode = lowImpactMode;
    }

    public event EventHandler<RegionObservation>? ObservationReceived;

    public event EventHandler<MechanicAlert>? AlertRaised;

    public event EventHandler<string>? Faulted;

    public string CaptureSourceName => _captureSource.Name;

    public bool IsRunning => _worker is { IsCompleted: false };

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
        {
            return;
        }

        _mechanicEngine.Reset();
        _readingGuard.Reset();
        _fingerprints.Clear();
        _cachedOcr.Clear();
        _cancellation = new CancellationTokenSource();
        _worker = Task.Run(() => RunAsync(_cancellation.Token));
    }

    public async Task StopAsync()
    {
        if (_worker is null)
        {
            return;
        }

        _cancellation?.Cancel();
        try
        {
            await _worker.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _worker = null;
            _cancellation?.Dispose();
            _cancellation = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);
        _ocrEngine.Dispose();
        _captureSource.Dispose();
        _disposed = true;
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var regions = _profile.Regions
            .Where(region => region.Enabled && !region.Bounds.IsEmpty)
            .ToArray();
        var nextCapture = regions.ToDictionary(region => region.Id, _ => DateTimeOffset.MinValue);
        string? lastFault = null;
        var lastFaultAt = DateTimeOffset.MinValue;

        while (!cancellationToken.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow;
            var didWork = false;

            foreach (var region in regions)
            {
                if (now < nextCapture[region.Id])
                {
                    continue;
                }

                didWork = true;
                var minimumInterval = _lowImpactMode ? 200 : 100;
                nextCapture[region.Id] = now.AddMilliseconds(
                    Math.Clamp(region.IntervalMilliseconds, minimumInterval, 60_000));

                try
                {
                    ProcessRegion(region);
                }
                catch (Exception exception) when (
                    exception is CaptureException or
                    InvalidOperationException or
                    IOException or
                    SharpGen.Runtime.SharpGenException)
                {
                    var faultNow = DateTimeOffset.UtcNow;
                    if (!string.Equals(lastFault, exception.Message, StringComparison.Ordinal) ||
                        faultNow - lastFaultAt > TimeSpan.FromSeconds(10))
                    {
                        Faulted?.Invoke(this, exception.Message);
                        lastFault = exception.Message;
                        lastFaultAt = faultNow;
                    }
                }
            }

            await Task.Delay(didWork ? 10 : 25, cancellationToken).ConfigureAwait(false);
        }
    }

    private void ProcessRegion(CaptureRegion region)
    {
        var frame = _captureSource.Capture(region.Bounds);
        if (frame is null)
        {
            return;
        }

        var processed = ImagePreprocessor.Process(frame, region.Processing);
        OcrResult ocr;
        if (_fingerprints.TryGetValue(region.Id, out var previousFingerprint) &&
            previousFingerprint == processed.Fingerprint &&
            _cachedOcr.TryGetValue(region.Id, out var cached))
        {
            ocr = cached with { CapturedAt = DateTimeOffset.UtcNow };
        }
        else
        {
            ocr = _ocrEngine.Recognize(processed);
            _fingerprints[region.Id] = processed.Fingerprint;
            _cachedOcr[region.Id] = ocr;
        }

        if (!OcrTextParser.TryParse(ocr.Text, region.Format, out var parsed, out var normalized))
        {
            ObservationReceived?.Invoke(
                this,
                new RegionObservation(
                    region,
                    ocr.Text,
                    ocr.Confidence,
                    null,
                    ocr.CapturedAt,
                    false));
            return;
        }

        var reading = new MetricReading(
            region.Id,
            parsed,
            normalized,
            ocr.Confidence,
            ocr.CapturedAt);
        var accepted = _readingGuard.TryAccept(region, reading);

        ObservationReceived?.Invoke(
            this,
            new RegionObservation(
                region,
                normalized,
                ocr.Confidence,
                parsed,
                ocr.CapturedAt,
                accepted));

        if (!accepted)
        {
            return;
        }

        foreach (var alert in _mechanicEngine.Evaluate(reading))
        {
            AlertRaised?.Invoke(this, alert);
        }
    }
}
