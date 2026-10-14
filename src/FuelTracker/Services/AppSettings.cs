using System.Globalization;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;

namespace FuelTracker.Services;

/// <summary>Device-local preferences. Not part of the database, so not included in backups.</summary>
public sealed class AppSettings
{
    const string DistanceKey = "default_distance_unit";
    const string VolumeKey = "default_volume_unit";

    readonly (DistanceUnit Distance, VolumeUnit Volume) _regionDefaults = Units.DefaultsForRegion(CurrentRegion());

    public DistanceUnit DefaultDistanceUnit
    {
        get => (DistanceUnit)Preferences.Default.Get(DistanceKey, (int)_regionDefaults.Distance);
        set => Preferences.Default.Set(DistanceKey, (int)value);
    }

    public VolumeUnit DefaultVolumeUnit
    {
        get => (VolumeUnit)Preferences.Default.Get(VolumeKey, (int)_regionDefaults.Volume);
        set => Preferences.Default.Set(VolumeKey, (int)value);
    }

    static string? CurrentRegion()
    {
        try
        {
            return RegionInfo.CurrentRegion.TwoLetterISORegionName;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
