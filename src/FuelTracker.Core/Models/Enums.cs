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
    Service = 2,
}

/// <summary>What was done in a <see cref="EntryKind.Service"/> entry. Add new types at the end.</summary>
public enum ServiceType
{
    OilChange = 0,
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

public static class ServiceTypeExtensions
{
    public static bool AppliesTo(this ServiceType service, Powertrain powertrain) => service switch
    {
        ServiceType.OilChange => powertrain.UsesFuel(),
        _ => true,
    };
}
