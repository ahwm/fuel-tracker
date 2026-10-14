using System.Globalization;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;
using FuelTracker.Core.Stats;

namespace FuelTracker.ViewModels;

public static class Palette
{
    public static readonly Color Fuel = Color.FromArgb("#EA580C");
    public static readonly Color Charge = Color.FromArgb("#2563EB");
    public static readonly Color Overall = Color.FromArgb("#0F766E");

    public static Color For(EntryKind kind) => kind == EntryKind.Fuel ? Fuel : Charge;
}

/// <summary>A vehicle on the home list.</summary>
public sealed record VehicleCard(int Id, string Name, string Description, string Powertrain, string Headline, string Detail)
{
    public static VehicleCard Create(Vehicle vehicle, VehicleStats stats)
    {
        var averages = new List<string>();
        foreach (var kind in new[] { EntryKind.Fuel, EntryKind.Charge })
        {
            if (stats.For(kind)?.AverageDistancePerUnit is double average)
            {
                averages.Add(DisplayFormat.Efficiency(average, kind, vehicle.DistanceUnit, vehicle.VolumeUnit));
            }
        }

        var headline = averages.Count > 0 ? string.Join(" · ", averages) + " avg" : "Not enough data for efficiency yet";
        var detail = stats.LastOdometer is double odometer
            ? $"{DisplayFormat.Distance(odometer, vehicle.DistanceUnit)} · {Plural(stats.EntryCount, "entry", "entries")}"
            : "No entries yet";

        var description = vehicle.Description == vehicle.Name ? string.Empty : vehicle.Description;
        return new VehicleCard(vehicle.Id, vehicle.Name, description,
            Choices.Powertrains[(int)vehicle.Powertrain], headline, detail);
    }

    internal static string Plural(int count, string one, string many) =>
        $"{count.ToString("N0", CultureInfo.CurrentCulture)} {(count == 1 ? one : many)}";
}

public sealed record StatTile(string Label, string Value);

/// <summary>Two tiles side by side.</summary>
public sealed record StatRow(StatTile Left, StatTile? Right);

/// <summary>A card of stats on the vehicle page, with an optional efficiency chart.</summary>
public sealed record StatSection(
    string Title,
    Color Accent,
    IReadOnlyList<StatRow> Rows,
    IReadOnlyList<double> Chart,
    string ChartCaption,
    string Note)
{
    const int ChartPoints = 30;

    public bool HasChart => Chart.Count >= 2;

    public static IEnumerable<StatSection> Build(Vehicle vehicle, VehicleStats stats)
    {
        if (vehicle.Powertrain.UsesFuel() || stats.Fuel is not null)
        {
            yield return ForKind(vehicle, stats.Fuel, EntryKind.Fuel);
        }

        if (vehicle.Powertrain.UsesCharging() || stats.Charge is not null)
        {
            yield return ForKind(vehicle, stats.Charge, EntryKind.Charge);
        }

        if (stats.EntryCount > 0)
        {
            yield return Overall(vehicle, stats);
        }
    }

    static StatSection ForKind(Vehicle vehicle, KindStats? stats, EntryKind kind)
    {
        var isFuel = kind == EntryKind.Fuel;
        var title = isFuel ? "Fuel economy" : "Charging";
        var notEnoughData = isFuel
            ? "Log two full-tank fill-ups to see your mileage."
            : "Log two charges to your usual level to see your efficiency.";

        if (stats is null)
        {
            return new StatSection(title, Palette.For(kind), [], [], string.Empty, notEnoughData);
        }

        string Efficiency(EfficiencyPoint? point) => point is null
            ? "—"
            : DisplayFormat.Efficiency(point.DistancePerUnit, kind, vehicle.DistanceUnit, vehicle.VolumeUnit);

        var tiles = new List<StatTile>();
        if (stats.AverageDistancePerUnit is double average)
        {
            tiles.Add(new("Average", DisplayFormat.Efficiency(average, kind, vehicle.DistanceUnit, vehicle.VolumeUnit)));
            tiles.Add(new(isFuel ? "Last fill-up" : "Last charge", Efficiency(stats.Last)));
            tiles.Add(new("Best", Efficiency(stats.Best)));
            tiles.Add(new("Worst", Efficiency(stats.Worst)));
        }

        tiles.Add(new("Spent", DisplayFormat.Money(stats.TotalCost)));
        tiles.Add(new("Average price", stats.AveragePricePerUnit is decimal price
            ? DisplayFormat.PricePerUnit(price, kind, vehicle.VolumeUnit)
            : "—"));
        tiles.Add(new(isFuel ? "Fuel added" : "Energy added",
            DisplayFormat.Quantity(stats.TotalQuantity, kind, vehicle.VolumeUnit)));
        tiles.Add(new(isFuel ? "Fill-ups" : "Charges", stats.EntryCount.ToString("N0", CultureInfo.CurrentCulture)));

        var chart = stats.Points
            .TakeLast(ChartPoints)
            .Select(p => Units.EfficiencyValue(p.DistancePerUnit, kind, vehicle.DistanceUnit, vehicle.VolumeUnit))
            .ToList();
        var unit = Units.EfficiencyUnit(kind, vehicle.DistanceUnit, vehicle.VolumeUnit);
        var caption = $"{unit}, last {chart.Count} {(isFuel ? "fill-ups" : "charges")}. Dashed line is the average.";

        var note = stats.Points.Count > 0 ? string.Empty : notEnoughData;
        return new StatSection(title, Palette.For(kind), Pair(tiles), chart, caption, note);
    }

    static StatSection Overall(Vehicle vehicle, VehicleStats stats)
    {
        var tiles = new List<StatTile>
        {
            new("Odometer", stats.LastOdometer is double odometer ? DisplayFormat.Distance(odometer, vehicle.DistanceUnit) : "—"),
            new("Distance tracked", DisplayFormat.Distance(stats.DistanceTracked, vehicle.DistanceUnit)),
            new("Total spent", DisplayFormat.Money(stats.TotalCost)),
            new("Cost per " + (vehicle.DistanceUnit == DistanceUnit.Miles ? "mile" : "km"),
                stats.CostPerDistance is decimal cost ? DisplayFormat.CostPerDistance(cost, vehicle.DistanceUnit) : "—"),
        };

        return new StatSection("Overall", Palette.Overall, Pair(tiles), [], string.Empty, string.Empty);
    }

    static List<StatRow> Pair(List<StatTile> tiles) =>
        tiles.Chunk(2).Select(pair => new StatRow(pair[0], pair.Length > 1 ? pair[1] : null)).ToList();
}

/// <summary>One fill-up or charge in a history list.</summary>
public sealed record EntryRow(int Id, EntryKind Kind, string Icon, Color Accent, string Title, string Subtitle, string Efficiency, string Flag)
{
    public Color AccentSoft => Accent.WithAlpha(0.15f);

    public static List<EntryRow> CreateAll(IEnumerable<LogEntry> entries, Vehicle vehicle, VehicleStats stats)
    {
        var points = new[] { stats.Fuel, stats.Charge }
            .Where(s => s is not null)
            .SelectMany(s => s!.Points)
            .ToDictionary(p => p.EntryId);
        return entries.Select(e => Create(e, vehicle, points)).ToList();
    }

    static EntryRow Create(LogEntry entry, Vehicle vehicle, IReadOnlyDictionary<int, EfficiencyPoint> points)
    {
        var isFuel = entry.Kind == EntryKind.Fuel;

        var title = DisplayFormat.Quantity(entry.Quantity, entry.Kind, vehicle.VolumeUnit);
        if (entry.TotalCost is decimal cost)
        {
            title += " · " + DisplayFormat.Money(cost);
        }

        var subtitle = new List<string>
        {
            entry.Date.ToString("d", CultureInfo.CurrentCulture),
            DisplayFormat.Distance(entry.Odometer, vehicle.DistanceUnit),
        };
        if (entry.ChargerType is ChargerType charger)
        {
            subtitle.Add(Choices.ChargerTypesShort[(int)charger]);
        }

        if (!string.IsNullOrWhiteSpace(entry.Location))
        {
            subtitle.Add(entry.Location.Trim());
        }

        var efficiency = points.TryGetValue(entry.Id, out var point)
            ? DisplayFormat.Efficiency(point.DistancePerUnit, entry.Kind, vehicle.DistanceUnit, vehicle.VolumeUnit)
            : string.Empty;

        var flag = !entry.IsFull ? "Partial"
            : entry.MissedPrevious ? "Missed previous"
            : string.Empty;

        return new EntryRow(entry.Id, entry.Kind, isFuel ? "⛽" : "⚡", Palette.For(entry.Kind),
            title, string.Join(" · ", subtitle), efficiency, flag);
    }
}
