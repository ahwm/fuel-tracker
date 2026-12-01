using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Models;
using FuelTracker.Core.Stats;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

public partial class VehicleDetailViewModel(FuelDatabase database) : ObservableObject, IQueryAttributable
{
    const int RecentLimit = 10;

    int _vehicleId;
    List<AddOption> _serviceOptions = [];

    public ObservableCollection<StatSection> Sections { get; } = [];

    public ObservableCollection<EntryRow> RecentEntries { get; } = [];

    [ObservableProperty]
    public partial string? Title { get; set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    /// <summary>VIN and plate, when set.</summary>
    [ObservableProperty]
    public partial string? Identity { get; set; }

    [ObservableProperty]
    public partial string? Notes { get; set; }

    [ObservableProperty]
    public partial bool CanAddFuel { get; set; }

    [ObservableProperty]
    public partial bool CanAddCharge { get; set; }

    [ObservableProperty]
    public partial bool CanAddService { get; set; }

    [ObservableProperty]
    public partial string? ServiceButtonText { get; set; }

    [ObservableProperty]
    public partial bool HasEntries { get; set; }

    [ObservableProperty]
    public partial bool HasMoreEntries { get; set; }

    [ObservableProperty]
    public partial string? SeeAllText { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _vehicleId = Query.Int(query, "id") ?? _vehicleId;

    public Task LoadAsync() => Ui.Guard(async () =>
    {
        var vehicle = await database.GetVehicleAsync(_vehicleId);
        if (vehicle is null)
        {
            await Ui.GoBack();
            return;
        }

        var entries = await database.GetEntriesAsync(vehicle.Id);
        var stats = StatsCalculator.Calculate(entries);

        Title = vehicle.Name;
        Description = vehicle.Description == vehicle.Name ? null : vehicle.Description;
        Identity = string.Join("   ", new[]
        {
            string.IsNullOrWhiteSpace(vehicle.Vin) ? null : $"VIN {vehicle.Vin}",
            string.IsNullOrWhiteSpace(vehicle.LicensePlate) ? null : $"Plate {vehicle.LicensePlate}",
        }.OfType<string>());
        Notes = vehicle.Notes;
        CanAddFuel = vehicle.Powertrain.UsesFuel();
        CanAddCharge = vehicle.Powertrain.UsesCharging();
        _serviceOptions = AddOption.ServicesFor(vehicle).ToList();
        CanAddService = _serviceOptions.Count > 0;
        ServiceButtonText = _serviceOptions.Count == 1 ? $"🛢️  Log {_serviceOptions[0].Label.ToLowerInvariant()}" : "🔧  Log service";

        Sections.Clear();
        foreach (var section in StatSection.Build(vehicle, stats))
        {
            Sections.Add(section);
        }

        RecentEntries.Clear();
        foreach (var row in EntryRow.CreateAll(entries.Take(RecentLimit), entries, vehicle, stats))
        {
            RecentEntries.Add(row);
        }

        HasEntries = entries.Count > 0;
        HasMoreEntries = entries.Count > RecentLimit;
        SeeAllText = $"See all {entries.Count:N0} entries";
    });

    [RelayCommand]
    Task AddFuel() => Ui.GoTo($"{Routes.EntryEdit}?vehicleId={_vehicleId}&kind={EntryKind.Fuel}");

    [RelayCommand]
    Task AddCharge() => Ui.GoTo($"{Routes.EntryEdit}?vehicleId={_vehicleId}&kind={EntryKind.Charge}");

    [RelayCommand]
    Task AddService() => AddOption.ChooseAndOpen(_serviceOptions, "Log service");

    [RelayCommand]
    Task EditVehicle() => Ui.GoTo($"{Routes.VehicleEdit}?id={_vehicleId}");

    [RelayCommand]
    Task SeeAll() => Ui.GoTo($"{Routes.Entries}?vehicleId={_vehicleId}");

    public Task OpenEntry(EntryRow row) => Ui.GoTo($"{Routes.EntryEdit}?id={row.Id}");
}
