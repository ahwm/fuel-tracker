using SQLite;

namespace FuelTracker.Core.Models;

/// <summary>A fill-up, an EV charge, or a service like an oil change.</summary>
[Table("Entries")]
public class LogEntry
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int VehicleId { get; set; }

    public EntryKind Kind { get; set; }

    public DateTime Date { get; set; }

    /// <summary>In the vehicle's distance unit.</summary>
    public double Odometer { get; set; }

    /// <summary>Gallons or liters for fuel (the vehicle's volume unit), kWh for charges, 0 for services.</summary>
    public double Quantity { get; set; }

    public decimal? PricePerUnit { get; set; }

    public decimal? TotalCost { get; set; }

    /// <summary>
    /// Fuel: the tank was filled. Charge: the battery was charged to the driver's usual level.
    /// Efficiency is measured between these entries.
    /// </summary>
    public bool IsFull { get; set; } = true;

    /// <summary>The driver skipped logging the entry before this one, so the gap can't be measured.</summary>
    public bool MissedPrevious { get; set; }

    public ChargerType? ChargerType { get; set; }

    /// <summary>Set for <see cref="EntryKind.Service"/> entries.</summary>
    public ServiceType? ServiceType { get; set; }

    public int? StartPercent { get; set; }

    public int? EndPercent { get; set; }

    public string? Location { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
