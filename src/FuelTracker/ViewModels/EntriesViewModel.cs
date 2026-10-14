using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Models;
using FuelTracker.Core.Stats;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

/// <summary>Full history for one vehicle.</summary>
public partial class EntriesViewModel(FuelDatabase database) : ObservableObject, IQueryAttributable
{
    int _vehicleId;

    public ObservableCollection<EntryRow> Entries { get; } = [];

    [ObservableProperty]
    public partial string? Title { get; set; }

    [ObservableProperty]
    public partial bool CanAddFuel { get; set; }

    [ObservableProperty]
    public partial bool CanAddCharge { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _vehicleId = Query.Int(query, "vehicleId") ?? _vehicleId;

    public Task LoadAsync() => Ui.Guard(async () =>
    {
        var vehicle = await database.GetVehicleAsync(_vehicleId);
        if (vehicle is null)
        {
            await Ui.GoBack();
            return;
        }

        var entries = await database.GetEntriesAsync(vehicle.Id);
        var rows = EntryRow.CreateAll(entries, vehicle, StatsCalculator.Calculate(entries));

        Title = $"{vehicle.Name} history";
        CanAddFuel = vehicle.Powertrain.UsesFuel();
        CanAddCharge = vehicle.Powertrain.UsesCharging();

        Entries.Clear();
        foreach (var row in rows)
        {
            Entries.Add(row);
        }
    });

    [RelayCommand]
    async Task Add()
    {
        EntryKind? kind = (CanAddFuel, CanAddCharge) switch
        {
            (true, false) => EntryKind.Fuel,
            (false, true) => EntryKind.Charge,
            _ => await Ui.Choose("Add", "Fill-up", "Charge") switch
            {
                "Fill-up" => EntryKind.Fuel,
                "Charge" => EntryKind.Charge,
                _ => null,
            },
        };

        if (kind is not null)
        {
            await Ui.GoTo($"{Routes.EntryEdit}?vehicleId={_vehicleId}&kind={kind}");
        }
    }

    public Task OpenEntry(EntryRow row) => Ui.GoTo($"{Routes.EntryEdit}?id={row.Id}");
}
