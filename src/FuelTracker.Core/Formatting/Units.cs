using FuelTracker.Core.Models;

namespace FuelTracker.Core.Formatting;

public static class Units
{
    const double KilometersPerMile = 1.609344;
    const double LitersPerUsGallon = 3.785411784;
    const double LitersPerImperialGallon = 4.54609;

    public static string DistanceShort(DistanceUnit unit) => unit == DistanceUnit.Miles ? "mi" : "km";

    public static string VolumeShort(VolumeUnit unit) => unit == VolumeUnit.Liters ? "L" : "gal";

    public static string VolumeSingular(VolumeUnit unit) => unit == VolumeUnit.Liters ? "liter" : "gallon";

    public static string VolumePlural(VolumeUnit unit) => unit == VolumeUnit.Liters ? "liters" : "gallons";

    public static string QuantityShort(EntryKind kind, VolumeUnit volume) =>
        kind == EntryKind.Charge ? "kWh" : VolumeShort(volume);

    public static string QuantitySingular(EntryKind kind, VolumeUnit volume) =>
        kind == EntryKind.Charge ? "kWh" : VolumeSingular(volume);

    /// <summary>
    /// The unit drivers expect for this vehicle. Metric distances use consumption (L/100 km, kWh/100 km);
    /// miles use mpg or mi/kWh. Miles with liters shows UK mpg, which is how UK drivers read it.
    /// </summary>
    public static string EfficiencyUnit(EntryKind kind, DistanceUnit distance, VolumeUnit volume)
    {
        if (kind == EntryKind.Charge)
        {
            return distance == DistanceUnit.Miles ? "mi/kWh" : "kWh/100 km";
        }

        return distance == DistanceUnit.Kilometers
            ? "L/100 km"
            : volume == VolumeUnit.UsGallons ? "mpg" : "mpg (UK)";
    }

    /// <summary>Converts raw distance-per-unit (in the vehicle's units) to the value shown for <see cref="EfficiencyUnit"/>.</summary>
    public static double EfficiencyValue(double distancePerUnit, EntryKind kind, DistanceUnit distance, VolumeUnit volume)
    {
        if (distancePerUnit <= 0)
        {
            return 0;
        }

        if (kind == EntryKind.Charge)
        {
            return distance == DistanceUnit.Miles ? distancePerUnit : 100 / distancePerUnit;
        }

        if (distance == DistanceUnit.Kilometers)
        {
            var kilometersPerLiter = distancePerUnit / LitersPer(volume);
            return 100 / kilometersPerLiter;
        }

        return volume switch
        {
            VolumeUnit.Liters => distancePerUnit * LitersPerImperialGallon,
            _ => distancePerUnit,
        };
    }

    /// <summary>Multiply a distance in <paramref name="from"/> by this to get <paramref name="to"/>.</summary>
    public static double DistanceFactor(DistanceUnit from, DistanceUnit to) => (from, to) switch
    {
        (DistanceUnit.Miles, DistanceUnit.Kilometers) => KilometersPerMile,
        (DistanceUnit.Kilometers, DistanceUnit.Miles) => 1 / KilometersPerMile,
        _ => 1,
    };

    /// <summary>Multiply a volume in <paramref name="from"/> by this to get <paramref name="to"/>.</summary>
    public static double VolumeFactor(VolumeUnit from, VolumeUnit to) => LitersPer(from) / LitersPer(to);

    /// <summary>Sensible default units for a two-letter region code.</summary>
    public static (DistanceUnit Distance, VolumeUnit Volume) DefaultsForRegion(string? regionCode) =>
        regionCode?.ToUpperInvariant() switch
        {
            "US" or "LR" or "MM" or "PR" => (DistanceUnit.Miles, VolumeUnit.UsGallons),
            "GB" => (DistanceUnit.Miles, VolumeUnit.Liters),
            _ => (DistanceUnit.Kilometers, VolumeUnit.Liters),
        };

    static double LitersPer(VolumeUnit unit) => unit switch
    {
        VolumeUnit.UsGallons => LitersPerUsGallon,
        VolumeUnit.ImperialGallons => LitersPerImperialGallon,
        _ => 1,
    };
}
