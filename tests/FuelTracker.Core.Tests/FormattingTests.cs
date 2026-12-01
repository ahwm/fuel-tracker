using System.Globalization;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;

namespace FuelTracker.Core.Tests;

public class FormattingTests
{
    static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");
    static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    [Theory]
    [InlineData("45,210", 45210)]
    [InlineData("12.345", 12.345)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("$45.12", 45.12)]
    [InlineData(" 3.5 gal", 3.5)]
    [InlineData("0,5", 0.5)]
    [InlineData(".5", 0.5)]
    [InlineData("1,234,567", 1234567)]
    public void Parses_us_input(string text, double expected)
    {
        Assert.True(NumberInput.TryParseDouble(text, out var value, Us));
        Assert.Equal(expected, value, 6);
    }

    [Theory]
    [InlineData("3,5", 3.5)]
    [InlineData("3.5", 3.5)] // Android number pads often only offer "."
    [InlineData("45.210", 45210)]
    [InlineData("1.234,56", 1234.56)]
    public void Parses_german_input(string text, double expected)
    {
        Assert.True(NumberInput.TryParseDouble(text, out var value, German));
        Assert.Equal(expected, value, 6);
    }

    [Fact]
    public void Parses_french_input_with_space_grouping()
    {
        Assert.True(NumberInput.TryParseDecimal("1 234,5 €", out var value, French));
        Assert.Equal(1234.5m, value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1.2,3,4")]
    public void Rejects_non_numbers(string? text)
    {
        Assert.False(NumberInput.TryParseDouble(text, out _, Us));
    }

    [Theory]
    [InlineData(EntryKind.Fuel, DistanceUnit.Miles, VolumeUnit.UsGallons, 30, 30, "mpg")]
    [InlineData(EntryKind.Fuel, DistanceUnit.Miles, VolumeUnit.ImperialGallons, 40, 40, "mpg (UK)")]
    [InlineData(EntryKind.Fuel, DistanceUnit.Miles, VolumeUnit.Liters, 10, 45.4609, "mpg (UK)")]
    [InlineData(EntryKind.Fuel, DistanceUnit.Kilometers, VolumeUnit.Liters, 15, 6.6667, "L/100 km")]
    [InlineData(EntryKind.Fuel, DistanceUnit.Kilometers, VolumeUnit.UsGallons, 37.85411784, 10, "L/100 km")]
    [InlineData(EntryKind.Charge, DistanceUnit.Miles, VolumeUnit.UsGallons, 3.5, 3.5, "mi/kWh")]
    [InlineData(EntryKind.Charge, DistanceUnit.Kilometers, VolumeUnit.Liters, 6, 16.6667, "kWh/100 km")]
    public void Efficiency_uses_the_expected_unit(
        EntryKind kind, DistanceUnit distance, VolumeUnit volume, double distancePerUnit, double expected, string unit)
    {
        Assert.Equal(unit, Units.EfficiencyUnit(kind, distance, volume));
        Assert.Equal(expected, Units.EfficiencyValue(distancePerUnit, kind, distance, volume), 3);
    }

    [Fact]
    public void Unit_factors_round_trip()
    {
        Assert.Equal(1.609344, Units.DistanceFactor(DistanceUnit.Miles, DistanceUnit.Kilometers), 6);
        Assert.Equal(1, Units.DistanceFactor(DistanceUnit.Miles, DistanceUnit.Kilometers)
            * Units.DistanceFactor(DistanceUnit.Kilometers, DistanceUnit.Miles), 9);
        Assert.Equal(3.785411784, Units.VolumeFactor(VolumeUnit.UsGallons, VolumeUnit.Liters), 6);
    }

    [Theory]
    [InlineData("US", DistanceUnit.Miles, VolumeUnit.UsGallons)]
    [InlineData("gb", DistanceUnit.Miles, VolumeUnit.Liters)]
    [InlineData("CA", DistanceUnit.Kilometers, VolumeUnit.Liters)]
    [InlineData(null, DistanceUnit.Kilometers, VolumeUnit.Liters)]
    public void Region_defaults(string? region, DistanceUnit distance, VolumeUnit volume)
    {
        Assert.Equal((distance, volume), Units.DefaultsForRegion(region));
    }

    [Theory]
    [InlineData(0, "same day")]
    [InlineData(1, "1 day")]
    [InlineData(14, "14 days")]
    public void Days_reads_naturally(int days, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Days(days));
    }

    [Theory]
    [InlineData(Powertrain.Gasoline, true)]
    [InlineData(Powertrain.PlugInHybrid, true)]
    [InlineData(Powertrain.Electric, false)]
    public void Oil_changes_apply_to_engines(Powertrain powertrain, bool expected)
    {
        Assert.Equal(expected, ServiceType.OilChange.AppliesTo(powertrain));
    }

    [Fact]
    public void Vehicle_description_skips_blank_parts()
    {
        var vehicle = new Vehicle { Year = 2021, Make = "Toyota", Model = "RAV4", Trim = " " };

        Assert.Equal("2021 Toyota RAV4", vehicle.Description);
    }
}
