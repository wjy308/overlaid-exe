namespace Overlaid.App.Ocr;

public readonly record struct PreprocessedImage(byte[] BmpBytes, ulong Fingerprint);
