namespace Overlaid.App.Capture;

public sealed class CapturedFrame
{
    public CapturedFrame(byte[] bgraPixels, int width, int height, int stride)
    {
        ArgumentNullException.ThrowIfNull(bgraPixels);
        if (width <= 0 || height <= 0 || stride < width * 4)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "캡처 프레임 크기가 잘못되었습니다.");
        }

        if (bgraPixels.Length < stride * height)
        {
            throw new ArgumentException("픽셀 버퍼가 프레임 크기보다 작습니다.", nameof(bgraPixels));
        }

        BgraPixels = bgraPixels;
        Width = width;
        Height = height;
        Stride = stride;
    }

    public byte[] BgraPixels { get; }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }
}
