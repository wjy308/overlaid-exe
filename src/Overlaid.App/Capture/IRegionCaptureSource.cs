using Overlaid.Core.Models;

namespace Overlaid.App.Capture;

public interface IRegionCaptureSource : IDisposable
{
    string Name { get; }

    CapturedFrame? Capture(PixelRect bounds);
}
