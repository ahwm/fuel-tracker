using System.Globalization;

namespace FuelTracker.Core.Formatting;

/// <summary>
/// Parses numbers typed on a phone keyboard. Android number pads often only offer ".", even where
/// "," is the decimal separator, so both are accepted. A single separator followed by exactly three
/// digits is treated as a thousands separator when it matches the culture's grouping character
/// ("45,210" in the US, "45.210" in Germany).
/// </summary>
public static class NumberInput
{
    public static bool TryParseDouble(string? text, out double value, CultureInfo? culture = null)
    {
        value = 0;
        var normalized = Normalize(text, culture ?? CultureInfo.CurrentCulture);
        return normalized is not null
            && double.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseDecimal(string? text, out decimal value, CultureInfo? culture = null)
    {
        value = 0;
        var normalized = Normalize(text, culture ?? CultureInfo.CurrentCulture);
        return normalized is not null
            && decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Returns an invariant-culture number string, or null if there's nothing numeric.</summary>
    static string? Normalize(string? text, CultureInfo culture)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        // Drops currency symbols, unit labels and spaces (including the non-breaking spaces some
        // cultures use for grouping).
        var cleaned = new string(text.Where(c => char.IsAsciiDigit(c) || c is '.' or ',' or '-').ToArray());
        if (!cleaned.Any(char.IsAsciiDigit))
        {
            return null;
        }

        var lastDot = cleaned.LastIndexOf('.');
        var lastComma = cleaned.LastIndexOf(',');

        char? decimalSeparator;
        if (lastDot >= 0 && lastComma >= 0)
        {
            decimalSeparator = lastDot > lastComma ? '.' : ',';
        }
        else if (lastDot < 0 && lastComma < 0)
        {
            decimalSeparator = null;
        }
        else
        {
            var separator = lastDot >= 0 ? '.' : ',';
            var index = Math.Max(lastDot, lastComma);
            var occurrences = cleaned.Count(c => c == separator);
            var digitsAfter = cleaned.Length - index - 1;
            var isGrouping = occurrences > 1
                || (index > 0 && digitsAfter == 3 && culture.NumberFormat.NumberGroupSeparator == separator.ToString());
            decimalSeparator = isGrouping ? null : separator;
        }

        if (decimalSeparator is null)
        {
            return cleaned.Replace(".", string.Empty).Replace(",", string.Empty);
        }

        var groupSeparator = decimalSeparator == '.' ? ',' : '.';
        return cleaned.Replace(groupSeparator.ToString(), string.Empty).Replace(decimalSeparator.Value, '.');
    }
}
