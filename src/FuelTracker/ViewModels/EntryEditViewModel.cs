using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

/// <summary>Adds or edits a fill-up, a charge or a service.</summary>
public partial class EntryEditViewModel : ObservableObject, IQueryAttributable
{
    const string CostHelp = "Enter the price or the total. The other is worked out for you.";

    readonly FuelDatabase _database;
    int? _entryId;
    int _vehicleId;
    EntryKind _kind;
    ServiceType? _serviceType;
    string _noun = "fill-up";
    bool _initialized;
    Vehicle? _vehicle;
    LogEntry? _existing;
    List<LogEntry> _otherEntries = [];

    public EntryEditViewModel(FuelDatabase database)
    {
        _database = database;
        Date = DateTime.Today;
        IsFull = true;
        ChargerTypeIndex = (int)ChargerType.HomeLevel2;
        CostNote = CostHelp;
    }

    [ObservableProperty]
    public partial string? PageTitle { get; set; }

    [ObservableProperty]
    public partial bool IsExisting { get; set; }

    [ObservableProperty]
    public partial bool IsCharge { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEnergy))]
    public partial bool IsService { get; set; }

    /// <summary>A fill-up or charge, which has an amount, a price and efficiency switches.</summary>
    public bool IsEnergy => !IsService;

    [ObservableProperty]
    public partial DateTime? Date { get; set; }

    [ObservableProperty]
    public partial string? Odometer { get; set; }

    [ObservableProperty]
    public partial string? Quantity { get; set; }

    [ObservableProperty]
    public partial string? PricePerUnit { get; set; }

    [ObservableProperty]
    public partial string? TotalCost { get; set; }

    [ObservableProperty]
    public partial bool IsFull { get; set; }

    [ObservableProperty]
    public partial bool MissedPrevious { get; set; }

    [ObservableProperty]
    public partial int ChargerTypeIndex { get; set; }

    [ObservableProperty]
    public partial string? StartPercent { get; set; }

    [ObservableProperty]
    public partial string? EndPercent { get; set; }

    [ObservableProperty]
    public partial string? Location { get; set; }

    [ObservableProperty]
    public partial string? Notes { get; set; }

    [ObservableProperty]
    public partial string? OdometerLabel { get; set; }

    [ObservableProperty]
    public partial string? OdometerHint { get; set; }

    [ObservableProperty]
    public partial string? QuantityLabel { get; set; }

    [ObservableProperty]
    public partial string? PriceLabel { get; set; }

    /// <summary>Help text, or the worked-out total or price once there's enough to calculate it.</summary>
    [ObservableProperty]
    public partial string? CostNote { get; set; }

    [ObservableProperty]
    public partial string? FullLabel { get; set; }

    [ObservableProperty]
    public partial string? FullHint { get; set; }

    [ObservableProperty]
    public partial string? MissedLabel { get; set; }

    [ObservableProperty]
    public partial string? MissedHint { get; set; }

    [ObservableProperty]
    public partial string? LocationPlaceholder { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _entryId = Query.Int(query, "id");
        _vehicleId = Query.Int(query, "vehicleId") ?? _vehicleId;
        _kind = Query.Enum<EntryKind>(query, "kind") ?? _kind;
        _serviceType = Query.Enum<ServiceType>(query, "service") ?? _serviceType;
    }

    public Task InitializeAsync() => Ui.Guard(async () =>
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        if (_entryId is int id)
        {
            _existing = await _database.GetEntryAsync(id);
            if (_existing is null)
            {
                await Ui.GoBack();
                return;
            }

            _vehicleId = _existing.VehicleId;
            _kind = _existing.Kind;
            _serviceType = _existing.ServiceType;
        }

        _vehicle = await _database.GetVehicleAsync(_vehicleId);
        if (_vehicle is null)
        {
            await Ui.GoBack();
            return;
        }

        _otherEntries = (await _database.GetEntriesAsync(_vehicleId)).Where(e => e.Id != _existing?.Id).ToList();
        SetLabels(_vehicle);

        if (_existing is not null)
        {
            Fill(_existing);
        }
        else if (_kind == EntryKind.Charge
            && _otherEntries.FirstOrDefault(e => e.Kind == EntryKind.Charge) is { } lastCharge)
        {
            // Home electricity rates rarely change, so start from the last charge.
            if (lastCharge.PricePerUnit is decimal price)
            {
                PricePerUnit = DisplayFormat.ForEditing(price);
            }

            if (lastCharge.ChargerType is ChargerType charger)
            {
                ChargerTypeIndex = (int)charger;
            }
        }

        if (_otherEntries.MaxBy(e => e.Odometer) is { } highest)
        {
            OdometerHint = $"Highest so far: {DisplayFormat.Distance(highest.Odometer, _vehicle.DistanceUnit)} on {highest.Date.ToString("d", CultureInfo.CurrentCulture)}";
        }
    });

    partial void OnQuantityChanged(string? value) => UpdateCostNote();

    partial void OnPricePerUnitChanged(string? value) => UpdateCostNote();

    partial void OnTotalCostChanged(string? value) => UpdateCostNote();

    [RelayCommand]
    Task Save() => Ui.Guard(async () =>
    {
        if (_vehicle is null)
        {
            return;
        }

        if (!NumberInput.TryParseDouble(Odometer, out var odometer) || odometer < 0)
        {
            await Ui.Alert("Check the odometer", "Enter the odometer reading.");
            return;
        }

        double quantity = 0;
        if (IsEnergy && (!NumberInput.TryParseDouble(Quantity, out quantity) || quantity <= 0))
        {
            var quantityWord = IsCharge ? "kWh" : Units.VolumePlural(_vehicle.VolumeUnit);
            await Ui.Alert("Check the amount", $"Enter how many {quantityWord} you added.");
            return;
        }

        if (!TryOptionalMoney(PricePerUnit, out var price) || !TryOptionalMoney(TotalCost, out var total))
        {
            await Ui.Alert("Check the cost", "Enter prices as numbers, like 3.49.");
            return;
        }

        if (!TryOptionalPercent(StartPercent, out var startPercent) || !TryOptionalPercent(EndPercent, out var endPercent))
        {
            await Ui.Alert("Check the battery level", "Enter battery levels from 0 to 100.");
            return;
        }

        if (IsService)
        {
            price = null;
        }
        else if (price is null && total is not null)
        {
            price = Math.Round(total.Value / (decimal)quantity, 3);
        }
        else if (total is null && price is not null)
        {
            total = Math.Round(price.Value * (decimal)quantity, 2);
        }

        var date = (Date ?? DateTime.Today).Date;
        if (FindOdometerProblem(date, odometer) is { } problem
            && !await Ui.Confirm("Check the odometer", problem, "Save anyway", "Fix it"))
        {
            return;
        }

        var entry = _existing ?? new LogEntry { VehicleId = _vehicle.Id, Kind = _kind };
        entry.Date = date;
        entry.Odometer = odometer;
        entry.Quantity = quantity;
        entry.PricePerUnit = price;
        entry.TotalCost = total;
        entry.IsFull = IsService || IsFull;
        entry.MissedPrevious = IsEnergy && MissedPrevious;
        entry.ServiceType = IsService ? _serviceType ?? ServiceType.OilChange : null;
        entry.ChargerType = IsCharge ? (ChargerType)ChargerTypeIndex : null;
        entry.StartPercent = IsCharge ? startPercent : null;
        entry.EndPercent = IsCharge ? endPercent : null;
        entry.Location = string.IsNullOrWhiteSpace(Location) ? null : Location.Trim();
        entry.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();

        await _database.SaveEntryAsync(entry);
        await Ui.GoBack();
    });

    [RelayCommand]
    Task Delete() => Ui.Guard(async () =>
    {
        if (_existing is null
            || !await Ui.Confirm($"Delete this {_noun}?", "This can't be undone.", "Delete"))
        {
            return;
        }

        await _database.DeleteEntryAsync(_existing.Id);
        await Ui.GoBack();
    });

    void SetLabels(Vehicle vehicle)
    {
        var isNew = _existing is null;
        IsExisting = !isNew;
        IsCharge = _kind == EntryKind.Charge;
        IsService = _kind == EntryKind.Service;
        OdometerLabel = $"Odometer ({Units.DistanceShort(vehicle.DistanceUnit)})";
        LocationPlaceholder = "Station or charger (optional)";

        if (IsService)
        {
            var name = Choices.ServiceTypes[(int)(_serviceType ?? ServiceType.OilChange)];
            _noun = name.ToLowerInvariant();
            PageTitle = (isNew ? "Log " : "Edit ") + _noun;
            LocationPlaceholder = "Shop, or DIY (optional)";
        }
        else if (IsCharge)
        {
            _noun = "charge";
            PageTitle = isNew ? "Add charge" : "Edit charge";
            QuantityLabel = "Energy added (kWh)";
            PriceLabel = "Price per kWh";
            FullLabel = "Charged to my usual level";
            FullHint = "Turn on if you charged to your normal target, like 80% or 100%. Efficiency is measured between these charges.";
            MissedLabel = "I missed logging the last charge";
            MissedHint = "The stretch before this charge is left out of your efficiency.";
        }
        else
        {
            var plural = Units.VolumePlural(vehicle.VolumeUnit);
            PageTitle = isNew ? "Add fill-up" : "Edit fill-up";
            QuantityLabel = char.ToUpperInvariant(plural[0]) + plural[1..];
            PriceLabel = $"Price per {Units.VolumeSingular(vehicle.VolumeUnit)}";
            FullLabel = "Filled the tank";
            FullHint = "Turn off for a partial fill. Mileage is measured between full tanks.";
            MissedLabel = "I missed logging the last fill-up";
            MissedHint = "The stretch before this fill-up is left out of your mileage.";
        }
    }

    void Fill(LogEntry entry)
    {
        Date = entry.Date;
        Odometer = DisplayFormat.ForEditing(entry.Odometer);
        Quantity = DisplayFormat.ForEditing(entry.Quantity);
        PricePerUnit = entry.PricePerUnit is decimal price ? DisplayFormat.ForEditing(price) : null;
        TotalCost = entry.TotalCost is decimal total ? DisplayFormat.ForEditing(total) : null;
        IsFull = entry.IsFull;
        MissedPrevious = entry.MissedPrevious;
        ChargerTypeIndex = (int)(entry.ChargerType ?? ChargerType.HomeLevel2);
        StartPercent = entry.StartPercent?.ToString(CultureInfo.CurrentCulture);
        EndPercent = entry.EndPercent?.ToString(CultureInfo.CurrentCulture);
        Location = entry.Location;
        Notes = entry.Notes;
    }

    void UpdateCostNote()
    {
        CostNote = CostHelp;
        if (_vehicle is null || !NumberInput.TryParseDouble(Quantity, out var quantity) || quantity <= 0)
        {
            return;
        }

        var hasPrice = NumberInput.TryParseDecimal(PricePerUnit, out var price);
        var hasTotal = NumberInput.TryParseDecimal(TotalCost, out var total);
        if (hasPrice && !hasTotal)
        {
            CostNote = $"Total: {DisplayFormat.Money(Math.Round(price * (decimal)quantity, 2))}";
        }
        else if (hasTotal && !hasPrice)
        {
            CostNote = $"Price: {DisplayFormat.PricePerUnit(Math.Round(total / (decimal)quantity, 3), _kind, _vehicle.VolumeUnit)}";
        }
    }

    /// <summary>Warns when the reading doesn't fit between earlier and later entries.</summary>
    string? FindOdometerProblem(DateTime date, double odometer)
    {
        var unit = _vehicle!.DistanceUnit;
        var earlierHigher = _otherEntries.Where(e => e.Date.Date < date && e.Odometer > odometer).MaxBy(e => e.Odometer);
        if (earlierHigher is not null)
        {
            return $"An earlier entry on {earlierHigher.Date.ToString("d", CultureInfo.CurrentCulture)} has a higher reading ({DisplayFormat.Distance(earlierHigher.Odometer, unit)}).";
        }

        var laterLower = _otherEntries.Where(e => e.Date.Date > date && e.Odometer < odometer).MinBy(e => e.Odometer);
        return laterLower is null
            ? null
            : $"A later entry on {laterLower.Date.ToString("d", CultureInfo.CurrentCulture)} has a lower reading ({DisplayFormat.Distance(laterLower.Odometer, unit)}).";
    }

    static bool TryOptionalMoney(string? text, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!NumberInput.TryParseDecimal(text, out var parsed) || parsed < 0)
        {
            return false;
        }

        value = parsed;
        return true;
    }

    static bool TryOptionalPercent(string? text, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!NumberInput.TryParseDouble(text, out var parsed) || parsed is < 0 or > 100)
        {
            return false;
        }

        value = (int)Math.Round(parsed);
        return true;
    }
}
