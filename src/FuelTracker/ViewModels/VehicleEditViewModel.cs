using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Models;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

public partial class VehicleEditViewModel : ObservableObject, IQueryAttributable
{
    const string ConvertEntries = "Convert my entries";
    const string KeepNumbers = "Keep the numbers as entered";

    readonly FuelDatabase _database;
    int? _vehicleId;
    bool _initialized;
    Vehicle? _existing;

    public VehicleEditViewModel(FuelDatabase database, AppSettings settings)
    {
        _database = database;
        PageTitle = "New vehicle";
        DistanceUnitIndex = (int)settings.DefaultDistanceUnit;
        VolumeUnitIndex = (int)settings.DefaultVolumeUnit;
    }

    [ObservableProperty]
    public partial string? PageTitle { get; set; }

    [ObservableProperty]
    public partial bool IsExisting { get; set; }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Year { get; set; }

    [ObservableProperty]
    public partial string? Make { get; set; }

    [ObservableProperty]
    public partial string? Model { get; set; }

    [ObservableProperty]
    public partial string? Trim { get; set; }

    [ObservableProperty]
    public partial string? Vin { get; set; }

    [ObservableProperty]
    public partial string? LicensePlate { get; set; }

    [ObservableProperty]
    public partial string? Notes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesFuel))]
    public partial int PowertrainIndex { get; set; }

    [ObservableProperty]
    public partial int DistanceUnitIndex { get; set; }

    [ObservableProperty]
    public partial int VolumeUnitIndex { get; set; }

    public bool UsesFuel => ((Powertrain)PowertrainIndex).UsesFuel();

    public void ApplyQueryAttributes(IDictionary<string, object> query) => _vehicleId = Query.Int(query, "id");

    public Task InitializeAsync() => Ui.Guard(async () =>
    {
        if (_initialized || _vehicleId is not int id)
        {
            return;
        }

        _initialized = true;
        _existing = await _database.GetVehicleAsync(id);
        if (_existing is null)
        {
            await Ui.GoBack();
            return;
        }

        PageTitle = "Edit vehicle";
        IsExisting = true;
        Name = _existing.Name;
        Year = _existing.Year?.ToString(CultureInfo.InvariantCulture);
        Make = _existing.Make;
        Model = _existing.Model;
        Trim = _existing.Trim;
        Vin = _existing.Vin;
        LicensePlate = _existing.LicensePlate;
        Notes = _existing.Notes;
        PowertrainIndex = (int)_existing.Powertrain;
        DistanceUnitIndex = (int)_existing.DistanceUnit;
        VolumeUnitIndex = (int)_existing.VolumeUnit;
    });

    [RelayCommand]
    Task Save() => Ui.Guard(async () =>
    {
        int? year = null;
        if (!string.IsNullOrWhiteSpace(Year))
        {
            if (!int.TryParse(Year.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                || parsed < 1886 || parsed > DateTime.Today.Year + 2)
            {
                await Ui.Alert("Check the year", "Enter a four-digit model year, like 2021.");
                return;
            }

            year = parsed;
        }

        var vin = Clean(Vin)?.ToUpperInvariant();
        if (vin is not null && vin.Length != 17 && _existing?.Vin != vin
            && !await Ui.Confirm("Check the VIN", $"VINs are usually 17 characters. This one has {vin.Length}.", "Save anyway", "Fix it"))
        {
            return;
        }

        var draft = new Vehicle
        {
            Year = year,
            Make = Clean(Make),
            Model = Clean(Model),
            Trim = Clean(Trim),
        };
        var name = Clean(Name) ?? (string.IsNullOrEmpty(draft.Description) ? null : draft.Description);
        if (name is null)
        {
            await Ui.Alert("Name this vehicle", "Enter a nickname, or a make and model.");
            return;
        }

        var vehicle = _existing ?? new Vehicle();
        var oldDistance = vehicle.DistanceUnit;
        var oldVolume = vehicle.VolumeUnit;

        vehicle.Name = name;
        vehicle.Year = draft.Year;
        vehicle.Make = draft.Make;
        vehicle.Model = draft.Model;
        vehicle.Trim = draft.Trim;
        vehicle.Vin = vin;
        vehicle.LicensePlate = Clean(LicensePlate)?.ToUpperInvariant();
        vehicle.Notes = Clean(Notes);
        vehicle.Powertrain = (Powertrain)PowertrainIndex;
        vehicle.DistanceUnit = (DistanceUnit)DistanceUnitIndex;
        vehicle.VolumeUnit = (VolumeUnit)VolumeUnitIndex;

        var unitsChanged = vehicle.DistanceUnit != oldDistance || vehicle.VolumeUnit != oldVolume;
        if (_existing is not null && unitsChanged && await _database.CountEntriesAsync(vehicle.Id) > 0)
        {
            var choice = await Ui.Choose("You changed units. What should happen to existing entries?", ConvertEntries, KeepNumbers);
            if (choice is null)
            {
                // Put the old units back so a second save still notices the change.
                vehicle.DistanceUnit = oldDistance;
                vehicle.VolumeUnit = oldVolume;
                return;
            }

            if (choice == ConvertEntries)
            {
                await _database.SaveVehicleConvertingEntriesAsync(vehicle, oldDistance, oldVolume);
                await Ui.GoBack();
                return;
            }
        }

        await _database.SaveVehicleAsync(vehicle);
        await Ui.GoTo(_existing is null ? $"../{Routes.VehicleDetail}?id={vehicle.Id}" : "..");
    });

    [RelayCommand]
    Task Delete() => Ui.Guard(async () =>
    {
        if (_existing is null)
        {
            return;
        }

        var entryCount = await _database.CountEntriesAsync(_existing.Id);
        var message = entryCount == 0
            ? "This can't be undone."
            : $"This also deletes {VehicleCard.Plural(entryCount, "entry", "entries")}. It can't be undone.";
        if (!await Ui.Confirm($"Delete {_existing.Name}?", message, "Delete"))
        {
            return;
        }

        await _database.DeleteVehicleAsync(_existing.Id);
        await Ui.GoTo(Routes.Vehicles);
    });

    static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
