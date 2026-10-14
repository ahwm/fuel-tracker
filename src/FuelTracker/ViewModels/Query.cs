using System.Globalization;

namespace FuelTracker.ViewModels;

/// <summary>Reads Shell navigation query values, which arrive as strings.</summary>
static class Query
{
    public static int? Int(IDictionary<string, object> query, string key) =>
        query.TryGetValue(key, out var value)
            && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    public static TEnum? Enum<TEnum>(IDictionary<string, object> query, string key) where TEnum : struct, System.Enum =>
        query.TryGetValue(key, out var value) && System.Enum.TryParse<TEnum>(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed)
            ? parsed
            : null;
}
