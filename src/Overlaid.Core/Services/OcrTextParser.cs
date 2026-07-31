using System.Globalization;
using System.Text;
using Overlaid.Core.Models;

namespace Overlaid.Core.Services;

public static class OcrTextParser
{
    public static bool TryParse(
        string? rawText,
        MetricFormat format,
        out decimal value,
        out string normalizedText)
    {
        normalizedText = Normalize(rawText);
        value = default;

        if (normalizedText.Length == 0)
        {
            return false;
        }

        return format switch
        {
            MetricFormat.Percent => TryParsePercent(normalizedText, out value),
            MetricFormat.Number => TryParseNumber(normalizedText, out value),
            MetricFormat.Duration => TryParseDuration(normalizedText, out value),
            _ => false
        };
    }

    public static string Normalize(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(rawText.Length);
        foreach (var character in rawText.Trim())
        {
            var mapped = character switch
            {
                'O' or 'o' => '0',
                'I' or 'l' or '|' => '1',
                ',' => '.',
                '：' => ':',
                '％' => '%',
                _ => character
            };

            if (char.IsDigit(mapped) || mapped is '.' or ':' or '/' or '%')
            {
                builder.Append(mapped);
            }
        }

        return builder.ToString();
    }

    private static bool TryParsePercent(string text, out decimal value)
    {
        var withoutPercent = text.TrimEnd('%');
        var slashIndex = withoutPercent.IndexOf('/');
        if (slashIndex > 0 &&
            TryParseInvariant(withoutPercent[..slashIndex], out var numerator) &&
            TryParseInvariant(withoutPercent[(slashIndex + 1)..], out var denominator) &&
            denominator > 0)
        {
            value = numerator / denominator * 100m;
            return value is >= 0m and <= 100m;
        }

        if (TryParseInvariant(withoutPercent, out value))
        {
            return value is >= 0m and <= 100m;
        }

        value = default;
        return false;
    }

    private static bool TryParseNumber(string text, out decimal value)
    {
        var slashIndex = text.IndexOf('/');
        var candidate = slashIndex > 0 ? text[..slashIndex] : text.TrimEnd('%');
        return TryParseInvariant(candidate, out value);
    }

    private static bool TryParseDuration(string text, out decimal value)
    {
        var parts = text.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length == 1)
        {
            return TryParseInvariant(parts[0], out value) && value >= 0m;
        }

        if (parts.Length is < 2 or > 3)
        {
            value = default;
            return false;
        }

        decimal total = 0m;
        foreach (var part in parts)
        {
            if (!TryParseInvariant(part, out var component) || component < 0m)
            {
                value = default;
                return false;
            }

            total = total * 60m + component;
        }

        value = total;
        return true;
    }

    private static bool TryParseInvariant(string text, out decimal value) =>
        decimal.TryParse(
            text,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
}
