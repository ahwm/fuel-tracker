using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Stats;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

/// <summary>Full history for one vehicle.</summary>
public partial class EntriesViewModel(FuelDatabase database) : ObservableObject, IQueryAttributable
{
    int _vehicleId;
    List<AddOption> _addOptions = [];

    public ObservableCollection<EntryRow> Entries { get; } = [];

    [ObservableProperty]
    public partial string? Title { get; set; }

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
        var rows = EntryRow.CreateAll(entries, entries, vehicle, StatsCalculator.Calculate(entries));

        Title = $"{vehicle.Name} history";
        _addOptions = AddOption.For(vehicle);

        Entries.Clear();
        foreach (var row in rows)
        {
            Entries.Add(row);
        }
    });

    [RelayCommand]
    Task Add() => AddOption.ChooseAndOpen(_addOptions, "Add");

    public Task OpenEntry(EntryRow row) => Ui.GoTo($"{Routes.EntryEdit}?id={row.Id}");
}
