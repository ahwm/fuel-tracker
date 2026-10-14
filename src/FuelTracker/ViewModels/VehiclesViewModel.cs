using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Stats;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

public partial class VehiclesViewModel(FuelDatabase database) : ObservableObject
{
    public ObservableCollection<VehicleCard> Vehicles { get; } = [];

    public Task LoadAsync() => Ui.Guard(async () =>
    {
        var cards = new List<VehicleCard>();
        foreach (var vehicle in await database.GetVehiclesAsync())
        {
            var stats = StatsCalculator.Calculate(await database.GetEntriesAsync(vehicle.Id));
            cards.Add(VehicleCard.Create(vehicle, stats));
        }

        Vehicles.Clear();
        foreach (var card in cards)
        {
            Vehicles.Add(card);
        }
    });

    [RelayCommand]
    Task AddVehicle() => Ui.GoTo(Routes.VehicleEdit);

    public Task OpenVehicle(VehicleCard card) => Ui.GoTo($"{Routes.VehicleDetail}?id={card.Id}");
}
