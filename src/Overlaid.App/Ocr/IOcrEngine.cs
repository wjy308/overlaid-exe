using Overlaid.Core.Models;

namespace Overlaid.App.Ocr;

public interface IOcrEngine : IDisposable
{
    OcrResult Recognize(PreprocessedImage image);
}
