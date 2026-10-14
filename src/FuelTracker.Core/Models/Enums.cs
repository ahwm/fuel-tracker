namespace FuelTracker.Core.Models;

public enum Powertrain
{
    Gasoline = 0,
    Diesel = 1,
    Hybrid = 2,
    PlugInHybrid = 3,
    Electric = 4,
}

public enum EntryKind
{
    Fuel = 0,
    Charge = 1,
}

public enum DistanceUnit
{
    Miles = 0,
    Kilometers = 1,
}

public enum VolumeUnit
{
    UsGallons = 0,
    ImperialGallons = 1,
    Liters = 2,
}

public enum ChargerType
{
    HomeLevel1 = 0,
    HomeLevel2 = 1,
    PublicLevel2 = 2,
    DcFast = 3,
    Other = 4,
}

public static class PowertrainExtensions
{
    public static bool UsesFuel(this Powertrain powertrain) => powertrain != Powertrain.Electric;

    public static bool UsesCharging(this Powertrain powertrain) =>
        powertrain is Powertrain.PlugInHybrid or Powertrain.Electric;
}
