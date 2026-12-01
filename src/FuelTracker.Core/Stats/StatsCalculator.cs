using FuelTracker.Core.Models;

namespace FuelTracker.Core.Stats;

/// <summary>One measured stretch between two full fill-ups (or two charges to the usual level).</summary>
/// <param name="EntryId">The entry that closes the stretch.</param>
public sealed record EfficiencyPoint(int EntryId, DateTime Date, double Distance, double Quantity)
{
    /// <summary>Miles or kilometers per gallon, liter or kWh, in the vehicle's own units.</summary>
    public double DistancePerUnit => Distance / Quantity;
}

public sealed class KindStats
{
    public required EntryKind Kind { get; init; }

    public required int EntryCount { get; init; }

    public required double TotalQuantity { get; init; }

    public required decimal TotalCost { get; init; }

    public required decimal? AveragePricePerUnit { get; init; }

    /// <summary>Ordered by odometer.</summary>
    public required IReadOnlyList<EfficiencyPoint> Points { get; init; }

    /// <summary>Total distance over total quantity across all measured stretches, so long stretches count more.</summary>
    public double? AverageDistancePerUnit =>
        Points.Count == 0 ? null : Points.Sum(p => p.Distance) / Points.Sum(p => p.Quantity);

    public EfficiencyPoint? Last => Points.Count == 0 ? null : Points[^1];

    public EfficiencyPoint? Best => Points.MaxBy(p => p.DistancePerUnit);

    public EfficiencyPoint? Worst => Points.MinBy(p => p.DistancePerUnit);
}

public sealed class ServiceStats
{
    public required int EntryCount { get; init; }

    public required decimal TotalCost { get; init; }

    /// <summary>The most recent service of each type, by date.</summary>
    public required IReadOnlyDictionary<ServiceType, LogEntry> LastByType { get; init; }

    public LogEntry? Last(ServiceType type) => LastByType.GetValueOrDefault(type);
}

public sealed class VehicleStats
{
    public KindStats? Fuel { get; init; }

    public KindStats? Charge { get; init; }

    public ServiceStats? Service { get; init; }

    public int EntryCount { get; init; }

    public double? FirstOdometer { get; init; }

    public double? LastOdometer { get; init; }

    public decimal TotalCost { get; init; }

    /// <summary>Running cost per mile or kilometer. Null until there's enough data.</summary>
    public decimal? CostPerDistance { get; init; }

    public double DistanceTracked =>
        FirstOdometer is double first && LastOdometer is double last ? last - first : 0;

    public KindStats? For(EntryKind kind) => kind switch
    {
        EntryKind.Fuel => Fuel,
        EntryKind.Charge => Charge,
        _ => null,
    };
}

public static class StatsCalculator
{
    public static VehicleStats Calculate(IEnumerable<LogEntry> entries)
    {
        var all = entries.ToList();
        if (all.Count == 0)
        {
            return new VehicleStats();
        }

        var first = all.Min(e => e.Odometer);
        var last = all.Max(e => e.Odometer);
        var distance = last - first;

        // The first fill-up or charge of each kind paid for energy used before tracking began,
        // so it's left out of cost per distance. Services all count.
        var costAfterFirst = all
            .Where(e => e.Kind != EntryKind.Service)
            .GroupBy(e => e.Kind)
            .Sum(group => Ordered(group).Skip(1).Sum(e => e.TotalCost ?? 0m))
            + all.Where(e => e.Kind == EntryKind.Service).Sum(e => e.TotalCost ?? 0m);

        return new VehicleStats
        {
            Fuel = ForKind(all, EntryKind.Fuel),
            Charge = ForKind(all, EntryKind.Charge),
            Service = ForServices(all),
            EntryCount = all.Count,
            FirstOdometer = first,
            LastOdometer = last,
            TotalCost = all.Sum(e => e.TotalCost ?? 0m),
            CostPerDistance = distance > 0 && costAfterFirst > 0 ? costAfterFirst / (decimal)distance : null,
        };
    }

    /// <summary>
    /// Full-tank method. Each full entry closes a stretch that started at the previous full entry.
    /// Partial entries in between add to the quantity. A stretch with a missed entry is skipped.
    /// Pass entries of a single kind.
    /// </summary>
    public static IReadOnlyList<EfficiencyPoint> CalculatePoints(IEnumerable<LogEntry> entries)
    {
        var points = new List<EfficiencyPoint>();
        double? anchorOdometer = null;
        double quantity = 0;
        var broken = false;

        foreach (var entry in Ordered(entries))
        {
            if (anchorOdometer is null)
            {
                if (entry.IsFull)
                {
                    anchorOdometer = entry.Odometer;
                }

                continue;
            }

            quantity += entry.Quantity;
            broken |= entry.MissedPrevious;

            if (!entry.IsFull)
            {
                continue;
            }

            var distance = entry.Odometer - anchorOdometer.Value;
            if (!broken && distance > 0 && quantity > 0)
            {
                points.Add(new EfficiencyPoint(entry.Id, entry.Date, distance, quantity));
            }

            anchorOdometer = entry.Odometer;
            quantity = 0;
            broken = false;
        }

        return points;
    }

    /// <summary>
    /// Maps each entry's id to the entry before it of the same kind (and service type), by date.
    /// The first entry of each kind has no previous entry.
    /// </summary>
    public static IReadOnlyDictionary<int, LogEntry> PreviousEntries(IEnumerable<LogEntry> entries)
    {
        var previous = new Dictionary<int, LogEntry>();
        foreach (var group in entries.GroupBy(e => (e.Kind, e.ServiceType)))
        {
            LogEntry? before = null;
            foreach (var entry in group.OrderBy(e => e.Date).ThenBy(e => e.Odometer).ThenBy(e => e.Id))
            {
                if (before is not null)
                {
                    previous[entry.Id] = before;
                }

                before = entry;
            }
        }

        return previous;
    }

    static ServiceStats? ForServices(List<LogEntry> all)
    {
        var services = all.Where(e => e.Kind == EntryKind.Service && e.ServiceType is not null).ToList();
        if (services.Count == 0)
        {
            return null;
        }

        return new ServiceStats
        {
            EntryCount = services.Count,
            TotalCost = services.Sum(e => e.TotalCost ?? 0m),
            LastByType = services
                .GroupBy(e => e.ServiceType!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(e => e.Date).ThenBy(e => e.Odometer).Last()),
        };
    }

    static KindStats? ForKind(List<LogEntry> all, EntryKind kind)
    {
        var items = all.Where(e => e.Kind == kind).ToList();
        if (items.Count == 0)
        {
            return null;
        }

        var priced = items.Where(e => e.TotalCost is not null && e.Quantity > 0).ToList();
        var pricedQuantity = priced.Sum(e => e.Quantity);

        return new KindStats
        {
            Kind = kind,
            EntryCount = items.Count,
            TotalQuantity = items.Sum(e => e.Quantity),
            TotalCost = items.Sum(e => e.TotalCost ?? 0m),
            AveragePricePerUnit = pricedQuantity > 0
                ? priced.Sum(e => e.TotalCost!.Value) / (decimal)pricedQuantity
                : null,
            Points = CalculatePoints(items),
        };
    }

    static IEnumerable<LogEntry> Ordered(IEnumerable<LogEntry> entries) =>
        entries.OrderBy(e => e.Odometer).ThenBy(e => e.Date).ThenBy(e => e.Id);
}
