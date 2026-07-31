using System.Runtime.InteropServices;
using Overlaid.Core.Models;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;
using D3D11MapFlags = Vortice.Direct3D11.MapFlags;
using DxgiResultCode = Vortice.DXGI.ResultCode;

namespace Overlaid.App.Capture;

public sealed class DesktopDuplicationCaptureSource : IRegionCaptureSource
{
    private readonly Lock _sync = new();
    private List<OutputSession> _sessions = [];
    private List<GraphicsDevice> _graphicsDevices = [];
    private bool _disposed;

    public DesktopDuplicationCaptureSource()
    {
        Initialize();
    }

    public string Name => "DXGI Desktop Duplication";

    public CapturedFrame? Capture(PixelRect bounds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (bounds.IsEmpty)
        {
            throw new ArgumentException("캡처 영역이 비어 있습니다.", nameof(bounds));
        }

        if (!CaptureLimits.IsSupported(bounds))
        {
            throw new CaptureException("OCR 영역이 너무 큽니다. 숫자 주변만 더 작게 선택해 주세요.");
        }

        lock (_sync)
        {
            var session = FindSession(bounds);
            try
            {
                return session.Capture(bounds);
            }
            catch (DesktopDuplicationLostException)
            {
                Initialize();
                return FindSession(bounds).Capture(bounds);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        lock (_sync)
        {
            DisposeResources();
            _disposed = true;
        }
    }

    private OutputSession FindSession(PixelRect bounds) =>
        _sessions.FirstOrDefault(session => session.DesktopBounds.Contains(bounds)) ??
        throw new CaptureException(
            "인식 영역이 한 모니터 안에 있어야 합니다. 모니터 경계를 넘지 않게 다시 선택해 주세요.");

    private void Initialize()
    {
        DisposeResources();

        using var factory = CreateDXGIFactory1<IDXGIFactory1>();
        var sessions = new List<OutputSession>();
        var graphicsDevices = new List<GraphicsDevice>();

        try
        {
            for (uint adapterIndex = 0; ; adapterIndex++)
            {
                var adapterResult = factory.EnumAdapters(adapterIndex, out var adapter);
                if (adapterResult == DxgiResultCode.NotFound)
                {
                    break;
                }

                ThrowIfFailed(adapterResult, "그래픽 어댑터를 열 수 없습니다.");
                using (adapter)
                {
                    ID3D11Device device;
                    ID3D11DeviceContext context;
                    var createResult = D3D11CreateDevice(
                        adapter,
                        DriverType.Unknown,
                        DeviceCreationFlags.BgraSupport,
                        [
                            FeatureLevel.Level_11_0,
                            FeatureLevel.Level_10_1,
                            FeatureLevel.Level_10_0
                        ],
                        out device,
                        out context);

                    ThrowIfFailed(createResult, "Direct3D 장치를 만들 수 없습니다.");
                    var graphicsDevice = new GraphicsDevice(device, context);
                    graphicsDevices.Add(graphicsDevice);
                    var sessionCountBeforeAdapter = sessions.Count;

                    for (uint outputIndex = 0; ; outputIndex++)
                    {
                        var outputResult = adapter.EnumOutputs(outputIndex, out var output);
                        if (outputResult == DxgiResultCode.NotFound)
                        {
                            break;
                        }

                        ThrowIfFailed(outputResult, "모니터 출력을 열 수 없습니다.");
                        using (output)
                        {
                            var description = output.Description;
                            if (!description.AttachedToDesktop ||
                                description.Rotation != ModeRotation.Identity)
                            {
                                continue;
                            }

                            using var output1 = output.QueryInterface<IDXGIOutput1>();
                            var duplication = output1.DuplicateOutput(device);
                            sessions.Add(new OutputSession(description, graphicsDevice, duplication));
                        }
                    }

                    if (sessions.Count == sessionCountBeforeAdapter)
                    {
                        graphicsDevices.Remove(graphicsDevice);
                        graphicsDevice.Dispose();
                    }
                }
            }

            if (sessions.Count == 0)
            {
                throw new CaptureException("캡처할 수 있는 모니터를 찾지 못했습니다.");
            }

            _sessions = sessions;
            _graphicsDevices = graphicsDevices;
        }
        catch
        {
            foreach (var session in sessions)
            {
                session.Dispose();
            }

            foreach (var graphicsDevice in graphicsDevices)
            {
                graphicsDevice.Dispose();
            }

            throw;
        }
    }

    private void DisposeResources()
    {
        foreach (var session in _sessions)
        {
            session.Dispose();
        }

        _sessions = [];

        foreach (var graphicsDevice in _graphicsDevices)
        {
            graphicsDevice.Dispose();
        }

        _graphicsDevices = [];
    }

    private static void ThrowIfFailed(Result result, string message)
    {
        if (result.Failure)
        {
            throw new CaptureException($"{message} ({result.ApiCode}: {result.Description})");
        }
    }

    private sealed class OutputSession : IDisposable
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly IDXGIOutputDuplication _duplication;
        private readonly Dictionary<(int Width, int Height), ID3D11Texture2D> _stagingTextures = [];
        private bool _disposed;

        public OutputSession(
            OutputDescription description,
            GraphicsDevice graphicsDevice,
            IDXGIOutputDuplication duplication)
        {
            var desktop = description.DesktopCoordinates;
            DesktopBounds = new PixelRect(
                desktop.Left,
                desktop.Top,
                desktop.Right - desktop.Left,
                desktop.Bottom - desktop.Top);
            _graphicsDevice = graphicsDevice;
            _duplication = duplication;
        }

        public PixelRect DesktopBounds { get; }

        public CapturedFrame? Capture(PixelRect bounds)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var acquireResult = _duplication.AcquireNextFrame(
                16,
                out var frameInfo,
                out var desktopResource);

            if (acquireResult == DxgiResultCode.WaitTimeout)
            {
                return null;
            }

            if (acquireResult == DxgiResultCode.AccessLost)
            {
                throw new DesktopDuplicationLostException();
            }

            ThrowIfFailed(acquireResult, "다음 화면 프레임을 가져오지 못했습니다.");

            try
            {
                if (frameInfo.LastPresentTime == 0)
                {
                    return null;
                }

                using (desktopResource)
                using (var sourceTexture = desktopResource.QueryInterface<ID3D11Texture2D>())
                {
                    var localLeft = bounds.X - DesktopBounds.X;
                    var localTop = bounds.Y - DesktopBounds.Y;
                    var sourceRegion = new Box(
                        localLeft,
                        localTop,
                        0,
                        localLeft + bounds.Width,
                        localTop + bounds.Height,
                        1);

                    var staging = GetOrCreateStagingTexture(bounds.Width, bounds.Height);
                    _graphicsDevice.Context.CopySubresourceRegion(
                        staging,
                        0,
                        0,
                        0,
                        0,
                        sourceTexture,
                        0,
                        sourceRegion);

                    var mapped = _graphicsDevice.Context.Map(
                        staging,
                        0,
                        MapMode.Read,
                        D3D11MapFlags.None);
                    try
                    {
                        var stride = checked(bounds.Width * 4);
                        var pixels = new byte[checked(stride * bounds.Height)];
                        for (var row = 0; row < bounds.Height; row++)
                        {
                            var source = nint.Add(mapped.DataPointer, checked(row * (int)mapped.RowPitch));
                            Marshal.Copy(source, pixels, row * stride, stride);
                        }

                        return new CapturedFrame(pixels, bounds.Width, bounds.Height, stride);
                    }
                    finally
                    {
                        _graphicsDevice.Context.Unmap(staging, 0);
                    }
                }
            }
            finally
            {
                _ = _duplication.ReleaseFrame();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (var texture in _stagingTextures.Values)
            {
                texture.Dispose();
            }

            _stagingTextures.Clear();
            _duplication.Dispose();
            _disposed = true;
        }

        private ID3D11Texture2D GetOrCreateStagingTexture(int width, int height)
        {
            var key = (width, height);
            if (_stagingTextures.TryGetValue(key, out var texture))
            {
                return texture;
            }

            var description = new Texture2DDescription
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                BindFlags = BindFlags.None,
                CPUAccessFlags = CpuAccessFlags.Read,
                MiscFlags = ResourceOptionFlags.None
            };

            texture = _graphicsDevice.Device.CreateTexture2D(description);
            _stagingTextures.Add(key, texture);
            return texture;
        }
    }

    private sealed class GraphicsDevice(
        ID3D11Device device,
        ID3D11DeviceContext context) : IDisposable
    {
        public ID3D11Device Device { get; } = device;

        public ID3D11DeviceContext Context { get; } = context;

        public void Dispose()
        {
            Context.Dispose();
            Device.Dispose();
        }
    }

    private sealed class DesktopDuplicationLostException : Exception;
}
