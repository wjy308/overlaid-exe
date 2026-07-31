using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Overlaid.Core.Models;

namespace Overlaid.App.Capture;

public sealed class ReplayCaptureSource : IRegionCaptureSource
{
    private readonly string[] _imagePaths;
    private int _nextImage;

    public ReplayCaptureSource(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"재생 이미지 폴더를 찾을 수 없습니다: {directory}");
        }

        _imagePaths = Directory
            .EnumerateFiles(directory)
            .Where(path => IsSupportedExtension(Path.GetExtension(path)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (_imagePaths.Length == 0)
        {
            throw new CaptureException("재생 폴더에 PNG, BMP 또는 JPEG 이미지가 없습니다.");
        }
    }

    public string Name => $"이미지 재생 모드 ({_imagePaths.Length}장)";

    public CapturedFrame Capture(PixelRect bounds)
    {
        if (!CaptureLimits.IsSupported(bounds))
        {
            throw new CaptureException("OCR 영역이 너무 큽니다. 숫자 주변만 더 작게 선택해 주세요.");
        }

        var path = _imagePaths[_nextImage];
        _nextImage = (_nextImage + 1) % _imagePaths.Length;

        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        BitmapSource source = decoder.Frames[0];

        if (source.Format != PixelFormats.Bgra32)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        }

        var crop = ResolveCrop(source, bounds);
        var cropped = new CroppedBitmap(source, crop);
        var stride = checked(crop.Width * 4);
        var pixels = new byte[checked(stride * crop.Height)];
        cropped.CopyPixels(pixels, stride, 0);
        return new CapturedFrame(pixels, crop.Width, crop.Height, stride);
    }

    public void Dispose()
    {
    }

    private static Int32Rect ResolveCrop(BitmapSource source, PixelRect bounds)
    {
        if (source.PixelWidth == bounds.Width && source.PixelHeight == bounds.Height)
        {
            return new Int32Rect(0, 0, source.PixelWidth, source.PixelHeight);
        }

        if (bounds.X < 0 ||
            bounds.Y < 0 ||
            bounds.Right > source.PixelWidth ||
            bounds.Bottom > source.PixelHeight)
        {
            throw new CaptureException(
                "재생 이미지 크기와 OCR 영역 좌표가 맞지 않습니다. " +
                "전체 화면 이미지 또는 영역 크기와 같은 이미지를 사용해 주세요.");
        }

        return new Int32Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private static bool IsSupportedExtension(string extension) =>
        extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
}
