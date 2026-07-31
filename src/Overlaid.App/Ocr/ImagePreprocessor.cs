using System.Buffers.Binary;
using Overlaid.App.Capture;
using Overlaid.Core.Models;

namespace Overlaid.App.Ocr;

public static class ImagePreprocessor
{
    private const int FileHeaderSize = 14;
    private const int DibHeaderSize = 40;
    private const int PaletteSize = 256 * 4;

    public static PreprocessedImage Process(
        CapturedFrame frame,
        ImageProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(options);

        var scale = Math.Clamp(options.Scale, 1, 6);
        var border = Math.Clamp(options.BorderPixels, 0, 32);
        var contentWidth = checked(frame.Width * scale);
        var contentHeight = checked(frame.Height * scale);
        var outputWidth = checked(contentWidth + border * 2);
        var outputHeight = checked(contentHeight + border * 2);
        var rowStride = (outputWidth + 3) & ~3;
        var pixelBytes = checked(rowStride * outputHeight);
        var pixelOffset = FileHeaderSize + DibHeaderSize + PaletteSize;
        var bmp = new byte[checked(pixelOffset + pixelBytes)];

        WriteBitmapHeaders(bmp, outputWidth, outputHeight, pixelOffset, pixelBytes);
        WriteGrayPalette(bmp);

        var threshold = options.ThresholdMode switch
        {
            ThresholdMode.Otsu => CalculateOtsuThreshold(frame),
            ThresholdMode.Fixed => options.FixedThreshold,
            ThresholdMode.None => (byte)0,
            _ => options.FixedThreshold
        };

        bmp.AsSpan(pixelOffset).Fill(255);
        var hash = 14695981039346656037UL;

        for (var sourceY = 0; sourceY < frame.Height; sourceY++)
        {
            var sourceRow = sourceY * frame.Stride;
            for (var sourceX = 0; sourceX < frame.Width; sourceX++)
            {
                var sourceOffset = sourceRow + sourceX * 4;
                var gray = ToGray(
                    frame.BgraPixels[sourceOffset + 2],
                    frame.BgraPixels[sourceOffset + 1],
                    frame.BgraPixels[sourceOffset]);

                var output = options.ThresholdMode == ThresholdMode.None
                    ? gray
                    : gray >= threshold ? (byte)255 : (byte)0;

                if (options.Invert)
                {
                    output = (byte)(255 - output);
                }

                hash ^= output;
                hash *= 1099511628211UL;

                for (var scaleY = 0; scaleY < scale; scaleY++)
                {
                    var outputY = border + sourceY * scale + scaleY;
                    var bitmapY = outputHeight - 1 - outputY;
                    var destinationRow = pixelOffset + bitmapY * rowStride;
                    var destinationX = border + sourceX * scale;
                    bmp.AsSpan(destinationRow + destinationX, scale).Fill(output);
                }
            }
        }

        Mix(ref hash, frame.Width);
        Mix(ref hash, frame.Height);
        Mix(ref hash, scale);
        Mix(ref hash, border);
        Mix(ref hash, (int)options.ThresholdMode);
        Mix(ref hash, threshold);
        Mix(ref hash, options.Invert ? 1 : 0);

        return new PreprocessedImage(bmp, hash);
    }

    private static void Mix(ref ulong hash, int value)
    {
        hash ^= unchecked((uint)value);
        hash *= 1099511628211UL;
    }

    private static byte CalculateOtsuThreshold(CapturedFrame frame)
    {
        Span<int> histogram = stackalloc int[256];

        for (var y = 0; y < frame.Height; y++)
        {
            var row = y * frame.Stride;
            for (var x = 0; x < frame.Width; x++)
            {
                var offset = row + x * 4;
                histogram[ToGray(
                    frame.BgraPixels[offset + 2],
                    frame.BgraPixels[offset + 1],
                    frame.BgraPixels[offset])]++;
            }
        }

        var total = frame.Width * frame.Height;
        long weightedSum = 0;
        for (var i = 0; i < histogram.Length; i++)
        {
            weightedSum += (long)i * histogram[i];
        }

        long backgroundSum = 0;
        var backgroundWeight = 0;
        var bestVariance = double.MinValue;
        byte bestThreshold = 127;

        for (var threshold = 0; threshold < histogram.Length; threshold++)
        {
            backgroundWeight += histogram[threshold];
            if (backgroundWeight == 0)
            {
                continue;
            }

            var foregroundWeight = total - backgroundWeight;
            if (foregroundWeight == 0)
            {
                break;
            }

            backgroundSum += (long)threshold * histogram[threshold];
            var backgroundMean = (double)backgroundSum / backgroundWeight;
            var foregroundMean = (double)(weightedSum - backgroundSum) / foregroundWeight;
            var meanDistance = backgroundMean - foregroundMean;
            var variance = (double)backgroundWeight * foregroundWeight * meanDistance * meanDistance;

            if (variance > bestVariance)
            {
                bestVariance = variance;
                bestThreshold = (byte)threshold;
            }
        }

        return bestThreshold;
    }

    private static byte ToGray(byte red, byte green, byte blue) =>
        (byte)((red * 77 + green * 150 + blue * 29) >> 8);

    private static void WriteBitmapHeaders(
        Span<byte> bmp,
        int width,
        int height,
        int pixelOffset,
        int pixelBytes)
    {
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp[2..], bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmp[10..], pixelOffset);

        BinaryPrimitives.WriteInt32LittleEndian(bmp[14..], DibHeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(bmp[18..], width);
        BinaryPrimitives.WriteInt32LittleEndian(bmp[22..], height);
        BinaryPrimitives.WriteInt16LittleEndian(bmp[26..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(bmp[28..], 8);
        BinaryPrimitives.WriteInt32LittleEndian(bmp[34..], pixelBytes);
        BinaryPrimitives.WriteInt32LittleEndian(bmp[46..], 256);
    }

    private static void WriteGrayPalette(Span<byte> bmp)
    {
        var paletteOffset = FileHeaderSize + DibHeaderSize;
        for (var index = 0; index < 256; index++)
        {
            var offset = paletteOffset + index * 4;
            bmp[offset] = (byte)index;
            bmp[offset + 1] = (byte)index;
            bmp[offset + 2] = (byte)index;
            bmp[offset + 3] = 0;
        }
    }
}
