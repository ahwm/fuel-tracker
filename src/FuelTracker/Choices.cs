namespace FuelTracker;

/// <summary>Picker labels. Each array is indexed by the matching enum's value.</summary>
public static class Choices
{
    public static readonly string[] Powertrains = ["Gas", "Diesel", "Hybrid", "Plug-in hybrid", "Electric"];

    public static readonly string[] DistanceUnits = ["Miles", "Kilometers"];

    public static readonly string[] VolumeUnits = ["US gallons", "Imperial gallons", "Liters"];

    public static readonly string[] ChargerTypes = ["Home, Level 1", "Home, Level 2", "Public Level 2", "DC fast charger", "Other"];

    public static readonly string[] ChargerTypesShort = ["Home L1", "Home L2", "Public L2", "DC fast", "Other"];

    public static readonly string[] ServiceTypes = ["Oil change"];
}
