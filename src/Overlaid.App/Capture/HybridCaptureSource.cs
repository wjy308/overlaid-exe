using Overlaid.Core.Models;

namespace Overlaid.App.Capture;

public sealed class HybridCaptureSource : IRegionCaptureSource
{
    private IRegionCaptureSource _current;
    private bool _disposed;

    public HybridCaptureSource()
    {
        try
        {
            _current = new DesktopDuplicationCaptureSource();
        }
        catch (Exception exception) when (exception is CaptureException or SharpGen.Runtime.SharpGenException)
        {
            FallbackReason = exception.Message;
            _current = new GdiRegionCaptureSource();
        }
    }

    public string Name => _current.Name;

    public string? FallbackReason { get; private set; }

    public CapturedFrame? Capture(PixelRect bounds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        try
        {
            return _current.Capture(bounds);
        }
        catch (Exception exception) when (
            _current is DesktopDuplicationCaptureSource &&
            exception is CaptureException or SharpGen.Runtime.SharpGenException)
        {
            FallbackReason = exception.Message;
            _current.Dispose();
            _current = new GdiRegionCaptureSource();
            return _current.Capture(bounds);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _current.Dispose();
        _disposed = true;
    }
}
