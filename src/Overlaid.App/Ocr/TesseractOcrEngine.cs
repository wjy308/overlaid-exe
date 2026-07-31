using TesseractOCR;
using TesseractOCR.Enums;
using Overlaid.Core.Models;
using PixImage = TesseractOCR.Pix.Image;

namespace Overlaid.App.Ocr;

public sealed class TesseractOcrEngine : IOcrEngine
{
    private readonly Engine _engine;

    public TesseractOcrEngine(string dataPath)
    {
        _engine = new Engine(dataPath, Language.English, EngineMode.LstmOnly);
        _engine.DefaultPageSegMode = PageSegMode.SingleLine;
        _ = _engine.SetVariable("tessedit_char_whitelist", "0123456789%:./");
        _ = _engine.SetVariable("load_system_dawg", false);
        _ = _engine.SetVariable("load_freq_dawg", false);
        _ = _engine.SetVariable("classify_bln_numeric_mode", true);
    }

    public OcrResult Recognize(PreprocessedImage image)
    {
        try
        {
            using var pix = PixImage.LoadFromMemory(image.BmpBytes);
            using var page = _engine.Process(pix, PageSegMode.SingleLine);
            return new OcrResult(
                page.Text.Trim(),
                Math.Clamp(page.MeanConfidence, 0f, 1f),
                DateTimeOffset.UtcNow);
        }
        catch (Exception exception) when (
            exception is TesseractOCR.Exceptions.TesseractException or
            TesseractOCR.Exceptions.LeptonicaException)
        {
            throw new InvalidOperationException("OCR 엔진이 선택 영역을 처리하지 못했습니다.", exception);
        }
    }

    public void Dispose() => _engine.Dispose();
}
