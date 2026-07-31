using System.ComponentModel;
using System.Runtime.InteropServices;
using Overlaid.App.Interop;
using Overlaid.Core.Models;

namespace Overlaid.App.Capture;

public sealed class GdiRegionCaptureSource : IRegionCaptureSource
{
    public string Name => "GDI 영역 캡처(호환 모드)";

    public CapturedFrame Capture(PixelRect bounds)
    {
        if (bounds.IsEmpty)
        {
            throw new ArgumentException("캡처 영역이 비어 있습니다.", nameof(bounds));
        }

        if (!CaptureLimits.IsSupported(bounds))
        {
            throw new CaptureException("OCR 영역이 너무 큽니다. 숫자 주변만 더 작게 선택해 주세요.");
        }

        var screenDc = NativeMethods.GetDC(nint.Zero);
        if (screenDc == nint.Zero)
        {
            throw new CaptureException("화면 장치 컨텍스트를 열 수 없습니다.");
        }

        nint memoryDc = nint.Zero;
        nint bitmap = nint.Zero;
        nint previousObject = nint.Zero;

        try
        {
            memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
            bitmap = NativeMethods.CreateCompatibleBitmap(screenDc, bounds.Width, bounds.Height);
            if (memoryDc == nint.Zero || bitmap == nint.Zero)
            {
                throw LastWin32CaptureException("캡처용 비트맵을 만들 수 없습니다.");
            }

            previousObject = NativeMethods.SelectObject(memoryDc, bitmap);
            if (!NativeMethods.BitBlt(
                    memoryDc,
                    0,
                    0,
                    bounds.Width,
                    bounds.Height,
                    screenDc,
                    bounds.X,
                    bounds.Y,
                    NativeMethods.Srccopy | NativeMethods.Captureblt))
            {
                throw LastWin32CaptureException("선택 영역을 복사하지 못했습니다.");
            }

            var stride = checked(bounds.Width * 4);
            var pixels = new byte[checked(stride * bounds.Height)];
            var bitmapInfo = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = bounds.Width,
                    Height = -bounds.Height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = NativeMethods.BiRgb,
                    SizeImage = (uint)pixels.Length
                }
            };

            var copiedLines = NativeMethods.GetDIBits(
                memoryDc,
                bitmap,
                0,
                (uint)bounds.Height,
                pixels,
                ref bitmapInfo,
                NativeMethods.DibRgbColors);

            if (copiedLines != bounds.Height)
            {
                throw LastWin32CaptureException("화면 픽셀을 읽지 못했습니다.");
            }

            return new CapturedFrame(pixels, bounds.Width, bounds.Height, stride);
        }
        finally
        {
            if (previousObject != nint.Zero && memoryDc != nint.Zero)
            {
                _ = NativeMethods.SelectObject(memoryDc, previousObject);
            }

            if (bitmap != nint.Zero)
            {
                _ = NativeMethods.DeleteObject(bitmap);
            }

            if (memoryDc != nint.Zero)
            {
                _ = NativeMethods.DeleteDC(memoryDc);
            }

            _ = NativeMethods.ReleaseDC(nint.Zero, screenDc);
        }
    }

    public void Dispose()
    {
    }

    private static CaptureException LastWin32CaptureException(string message)
    {
        var error = Marshal.GetLastWin32Error();
        return error == 0
            ? new CaptureException(message)
            : new CaptureException(message, new Win32Exception(error));
    }
}
