using FuelTracker.Core.Models;
using FuelTracker.Core.Stats;

namespace FuelTracker.Core.Tests;

public class StatsCalculatorTests
{
    static int _nextId = 1;

    static LogEntry Fuel(double odometer, double gallons, decimal? cost = null, bool full = true, bool missed = false) => new()
    {
        Id = _nextId++,
        Kind = EntryKind.Fuel,
        Date = new DateTime(2026, 1, 1).AddDays(odometer / 100),
        Odometer = odometer,
        Quantity = gallons,
        TotalCost = cost,
        IsFull = full,
        MissedPrevious = missed,
    };

    static LogEntry Charge(double odometer, double kwh, decimal? cost = null, bool full = true) => new()
    {
        Id = _nextId++,
        Kind = EntryKind.Charge,
        Date = new DateTime(2026, 1, 1).AddDays(odometer / 100),
        Odometer = odometer,
        Quantity = kwh,
        TotalCost = cost,
        IsFull = full,
    };

    [Fact]
    public void Full_to_full_stretches_become_points()
    {
        var points = StatsCalculator.CalculatePoints([Fuel(1000, 10), Fuel(1300, 10), Fuel(1620, 10)]);

        Assert.Equal([30.0, 32.0], points.Select(p => p.DistancePerUnit));
    }

    [Fact]
    public void Partial_fills_add_to_the_next_full_stretch()
    {
        var points = StatsCalculator.CalculatePoints([Fuel(1000, 10), Fuel(1150, 5, full: false), Fuel(1300, 5)]);

        var point = Assert.Single(points);
        Assert.Equal(300, point.Distance);
        Assert.Equal(10, point.Quantity);
    }

    [Fact]
    public void Missed_entry_skips_that_stretch_only()
    {
        var points = StatsCalculator.CalculatePoints(
            [Fuel(1000, 10), Fuel(1300, 10, missed: true), Fuel(1600, 10)]);

        var point = Assert.Single(points);
        Assert.Equal(30, point.DistancePerUnit);
    }

    [Fact]
    public void Entries_before_the_first_full_one_are_ignored()
    {
        var points = StatsCalculator.CalculatePoints([Fuel(900, 4, full: false), Fuel(1000, 10), Fuel(1300, 10)]);

        Assert.Equal(30, Assert.Single(points).DistancePerUnit);
    }

    [Fact]
    public void Input_order_does_not_matter()
    {
        var points = StatsCalculator.CalculatePoints([Fuel(1620, 10), Fuel(1000, 10), Fuel(1300, 10)]);

        Assert.Equal([30.0, 32.0], points.Select(p => p.DistancePerUnit));
    }

    [Fact]
    public void Average_is_weighted_by_distance()
    {
        var stats = StatsCalculator.Calculate([Fuel(0, 10), Fuel(100, 10), Fuel(500, 10)]);

        // 500 miles on 20 gallons, not the mean of 10 and 40.
        Assert.Equal(25, stats.Fuel!.AverageDistancePerUnit);
        Assert.Equal(40, stats.Fuel.Best!.DistancePerUnit);
        Assert.Equal(10, stats.Fuel.Worst!.DistancePerUnit);
        Assert.Equal(40, stats.Fuel.Last!.DistancePerUnit);
    }

    [Fact]
    public void Cost_per_distance_leaves_out_the_first_fill()
    {
        var stats = StatsCalculator.Calculate([Fuel(1000, 10, 30m), Fuel(1300, 10, 32m), Fuel(1620, 10, 34m)]);

        Assert.Equal(96m, stats.TotalCost);
        Assert.Equal(620, stats.DistanceTracked);
        Assert.Equal(66m / 620m, stats.CostPerDistance);
    }

    [Fact]
    public void Average_price_uses_only_priced_entries()
    {
        var stats = StatsCalculator.Calculate([Fuel(1000, 10, 35m), Fuel(1300, 10)]);

        Assert.Equal(3.5m, stats.Fuel!.AveragePricePerUnit);
        Assert.Equal(20, stats.Fuel.TotalQuantity);
    }

    [Fact]
    public void Plug_in_hybrid_keeps_fuel_and_charge_separate()
    {
        var stats = StatsCalculator.Calculate(
        [
            Fuel(1000, 8, 28m), Charge(1040, 10, 1.5m), Charge(1080, 10, 1.5m), Fuel(1400, 8, 28m),
        ]);

        Assert.Equal(50, Assert.Single(stats.Fuel!.Points).DistancePerUnit);
        Assert.Equal(4, Assert.Single(stats.Charge!.Points).DistancePerUnit);
        Assert.Equal(4, stats.EntryCount);
        Assert.Equal(29.5m / 400m, stats.CostPerDistance);
    }

    [Fact]
    public void No_entries_gives_empty_stats()
    {
        var stats = StatsCalculator.Calculate([]);

        Assert.Null(stats.Fuel);
        Assert.Null(stats.Charge);
        Assert.Equal(0, stats.DistanceTracked);
        Assert.Null(stats.CostPerDistance);
    }
}
