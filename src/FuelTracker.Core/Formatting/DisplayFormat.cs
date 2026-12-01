using System.Globalization;
using FuelTracker.Core.Models;

namespace FuelTracker.Core.Formatting;

/// <summary>Culture-aware text for values shown to the driver.</summary>
public static class DisplayFormat
{
    static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Distance(double value, DistanceUnit unit) =>
        $"{value.ToString("N0", Culture)} {Units.DistanceShort(unit)}";

    public static string Quantity(double value, EntryKind kind, VolumeUnit volume)
    {
        var format = kind == EntryKind.Charge ? "N1" : volume == VolumeUnit.Liters ? "N2" : "N3";
        return $"{value.ToString(format, Culture)} {Units.QuantityShort(kind, volume)}";
    }

    public static string Money(decimal value) => value.ToString("C2", Culture);

    public static string PricePerUnit(decimal value, EntryKind kind, VolumeUnit volume) =>
        $"{value.ToString("C3", Culture)}/{Units.QuantityShort(kind, volume)}";

    public static string CostPerDistance(decimal value, DistanceUnit unit) =>
        $"{value.ToString("C3", Culture)}/{Units.DistanceShort(unit)}";

    public static string Efficiency(double distancePerUnit, EntryKind kind, DistanceUnit distance, VolumeUnit volume)
    {
        var unit = Units.EfficiencyUnit(kind, distance, volume);
        var value = Units.EfficiencyValue(distancePerUnit, kind, distance, volume);
        var format = unit == "mi/kWh" ? "N2" : "N1";
        return $"{value.ToString(format, Culture)} {unit}";
    }

    /// <summary>"same day", "1 day" or "12 days".</summary>
    public static string Days(int days) => days switch
    {
        0 => "same day",
        1 => "1 day",
        _ => $"{days.ToString("N0", Culture)} days",
    };

    /// <summary>Plain number for an editable text field (no grouping separators).</summary>
    public static string ForEditing(double value) => value.ToString("0.###", Culture);

    public static string ForEditing(decimal value) => value.ToString("0.###", Culture);
}
