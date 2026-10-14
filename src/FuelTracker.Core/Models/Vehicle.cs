using System.Globalization;
using SQLite;

namespace FuelTracker.Core.Models;

[Table("Vehicles")]
public class Vehicle
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull]
    public string Name { get; set; } = string.Empty;

    public int? Year { get; set; }

    public string? Make { get; set; }

    public string? Model { get; set; }

    public string? Trim { get; set; }

    public string? Vin { get; set; }

    public string? LicensePlate { get; set; }

    public Powertrain Powertrain { get; set; }

    public DistanceUnit DistanceUnit { get; set; }

    /// <summary>Unit for fuel entries. Ignored for charges, which are always kWh.</summary>
    public VolumeUnit VolumeUnit { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>"2021 Toyota RAV4 XLE", skipping any blank parts.</summary>
    [Ignore]
    public string Description => string.Join(' ',
        new[] { Year?.ToString(CultureInfo.InvariantCulture), Make, Model, Trim }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Select(part => part!.Trim()));
}
