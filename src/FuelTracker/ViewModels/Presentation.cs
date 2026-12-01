using System.Globalization;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;
using FuelTracker.Core.Stats;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

public static class Palette
{
    public static readonly Color Fuel = Color.FromArgb("#EA580C");
    public static readonly Color Charge = Color.FromArgb("#2563EB");
    public static readonly Color Overall = Color.FromArgb("#0F766E");
    public static readonly Color Service = Color.FromArgb("#7C3AED");

    public static Color For(EntryKind kind) => kind switch
    {
        EntryKind.Fuel => Fuel,
        EntryKind.Charge => Charge,
        _ => Service,
    };
}

/// <summary>Something the driver can log for a vehicle, with the query that opens its form.</summary>
public sealed record AddOption(string Label, string Query)
{
    public static List<AddOption> For(Vehicle vehicle)
    {
        var options = new List<AddOption>();
        if (vehicle.Powertrain.UsesFuel())
        {
            options.Add(new("Fill-up", $"vehicleId={vehicle.Id}&kind={EntryKind.Fuel}"));
        }

        if (vehicle.Powertrain.UsesCharging())
        {
            options.Add(new("Charge", $"vehicleId={vehicle.Id}&kind={EntryKind.Charge}"));
        }

        options.AddRange(ServicesFor(vehicle));
        return options;
    }

    public static IEnumerable<AddOption> ServicesFor(Vehicle vehicle) =>
        Enum.GetValues<ServiceType>()
            .Where(type => type.AppliesTo(vehicle.Powertrain))
            .Select(type => new AddOption(
                Choices.ServiceTypes[(int)type],
                $"vehicleId={vehicle.Id}&kind={EntryKind.Service}&service={type}"));

    /// <summary>Opens the only option's form, or asks which one when there are several.</summary>
    public static async Task ChooseAndOpen(IReadOnlyList<AddOption> options, string title)
    {
        var option = options.Count == 1 ? options[0] : null;
        if (options.Count > 1)
        {
            var label = await Ui.Choose(title, options.Select(o => o.Label).ToArray());
            option = options.FirstOrDefault(o => o.Label == label);
        }

        if (option is not null)
        {
            await Ui.GoTo($"{Routes.EntryEdit}?{option.Query}");
        }
    }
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

        if (vehicle.Powertrain.UsesFuel() || stats.Service is not null)
        {
            yield return Maintenance(vehicle, stats);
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

    static StatSection Maintenance(Vehicle vehicle, VehicleStats stats)
    {
        var tiles = new List<StatTile>();
        var oilChange = stats.Service?.Last(ServiceType.OilChange);
        if (oilChange is not null)
        {
            var driven = (stats.LastOdometer ?? oilChange.Odometer) - oilChange.Odometer;
            var days = Math.Max(0, (DateTime.Today - oilChange.Date.Date).Days);
            tiles.Add(new("Last oil change", oilChange.Date.ToString("d", CultureInfo.CurrentCulture)));
            tiles.Add(new("At", DisplayFormat.Distance(oilChange.Odometer, vehicle.DistanceUnit)));
            tiles.Add(new("Driven since", DisplayFormat.Distance(driven, vehicle.DistanceUnit)));
            tiles.Add(new("Time since", DisplayFormat.Days(days)));
        }

        if (stats.Service is { } service)
        {
            tiles.Add(new("Services", service.EntryCount.ToString("N0", CultureInfo.CurrentCulture)));
            tiles.Add(new("Spent", DisplayFormat.Money(service.TotalCost)));
        }

        var note = oilChange is null && vehicle.Powertrain.UsesFuel()
            ? "Log an oil change to see how far and how long it's been since the last one."
            : string.Empty;
        return new StatSection("Maintenance", Palette.Service, Pair(tiles), [], string.Empty, note);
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

/// <summary>One fill-up, charge or service in a history list.</summary>
/// <param name="Highlight">Efficiency for fill-ups and charges, distance since the last one for services.</param>
public sealed record EntryRow(int Id, EntryKind Kind, string Icon, Color Accent, string Title, string Subtitle, string Highlight, string Flag)
{
    public Color AccentSoft => Accent.WithAlpha(0.15f);

    /// <param name="allEntries">Every entry for the vehicle, so rows can find the entry before them even when only some are shown.</param>
    public static List<EntryRow> CreateAll(IEnumerable<LogEntry> entries, IEnumerable<LogEntry> allEntries, Vehicle vehicle, VehicleStats stats)
    {
        var points = new[] { stats.Fuel, stats.Charge }
            .Where(s => s is not null)
            .SelectMany(s => s!.Points)
            .ToDictionary(p => p.EntryId);
        var previous = StatsCalculator.PreviousEntries(allEntries);
        return entries.Select(e => Create(e, vehicle, points, previous)).ToList();
    }

    static EntryRow Create(
        LogEntry entry,
        Vehicle vehicle,
        IReadOnlyDictionary<int, EfficiencyPoint> points,
        IReadOnlyDictionary<int, LogEntry> previousEntries)
    {
        var previous = previousEntries.GetValueOrDefault(entry.Id);

        var title = entry.Kind == EntryKind.Service
            ? Choices.ServiceTypes[(int)(entry.ServiceType ?? ServiceType.OilChange)]
            : DisplayFormat.Quantity(entry.Quantity, entry.Kind, vehicle.VolumeUnit);
        if (entry.TotalCost is decimal cost)
        {
            title += " · " + DisplayFormat.Money(cost);
        }

        var subtitle = new List<string>
        {
            entry.Date.ToString("d", CultureInfo.CurrentCulture),
            DisplayFormat.Distance(entry.Odometer, vehicle.DistanceUnit),
        };
        if (previous is not null)
        {
            subtitle.Add(DisplayFormat.Days((entry.Date.Date - previous.Date.Date).Days));
        }

        if (entry.ChargerType is ChargerType charger)
        {
            subtitle.Add(Choices.ChargerTypesShort[(int)charger]);
        }

        if (!string.IsNullOrWhiteSpace(entry.Location))
        {
            subtitle.Add(entry.Location.Trim());
        }

        string highlight;
        if (entry.Kind == EntryKind.Service)
        {
            highlight = previous is null
                ? string.Empty
                : "+" + DisplayFormat.Distance(entry.Odometer - previous.Odometer, vehicle.DistanceUnit);
        }
        else
        {
            highlight = points.TryGetValue(entry.Id, out var point)
                ? DisplayFormat.Efficiency(point.DistancePerUnit, entry.Kind, vehicle.DistanceUnit, vehicle.VolumeUnit)
                : string.Empty;
        }

        var flag = entry.Kind == EntryKind.Service ? string.Empty
            : !entry.IsFull ? "Partial"
            : entry.MissedPrevious ? "Missed previous"
            : string.Empty;

        var icon = entry.Kind switch
        {
            EntryKind.Fuel => "⛽",
            EntryKind.Charge => "⚡",
            _ => "🛢️",
        };

        return new EntryRow(entry.Id, entry.Kind, icon, Palette.For(entry.Kind),
            title, string.Join(" · ", subtitle), highlight, flag);
    }
}
