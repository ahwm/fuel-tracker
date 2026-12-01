using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FuelTracker.Core.Data;
using FuelTracker.Core.Models;
using FuelTracker.Services;

namespace FuelTracker.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    static readonly Uri SourceUri = new("https://github.com/ahwm/fuel-tracker");

    readonly AppSettings _settings;
    readonly BackupService _backup;

    public SettingsViewModel(AppSettings settings, BackupService backup)
    {
        _settings = settings;
        _backup = backup;
        DistanceUnitIndex = (int)settings.DefaultDistanceUnit;
        VolumeUnitIndex = (int)settings.DefaultVolumeUnit;
    }

    public string Version => $"Version {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";

    public string SourceLink => SourceUri.Host + SourceUri.AbsolutePath;

    [ObservableProperty]
    public partial int DistanceUnitIndex { get; set; }

    [ObservableProperty]
    public partial int VolumeUnitIndex { get; set; }

    [ObservableProperty]
    public partial bool IsWorking { get; set; }

    partial void OnDistanceUnitIndexChanged(int value)
    {
        if (value >= 0)
        {
            _settings.DefaultDistanceUnit = (DistanceUnit)value;
        }
    }

    partial void OnVolumeUnitIndexChanged(int value)
    {
        if (value >= 0)
        {
            _settings.DefaultVolumeUnit = (VolumeUnit)value;
        }
    }

    [RelayCommand]
    Task OpenSource() => Ui.Guard(() => Browser.Default.OpenAsync(SourceUri, BrowserLaunchMode.SystemPreferred));

    [RelayCommand]
    Task Export() => Busy(async () =>
    {
        var result = await _backup.ExportAsync();
        if (result.IsSuccessful)
        {
            await Ui.Alert("Backup saved", $"Saved to {result.FilePath}");
        }
        else if (result.Exception is { } error
            && !error.Message.Contains("cancel", StringComparison.OrdinalIgnoreCase))
        {
            await Ui.Alert("Backup not saved", error.Message);
        }
    });

    [RelayCommand]
    Task Import() => Busy(async () =>
    {
        PickedBackup? backup;
        try
        {
            backup = await _backup.PickBackupAsync();
        }
        catch (InvalidBackupException ex)
        {
            await Ui.Alert("Can't import this file", ex.Message);
            return;
        }

        if (backup is null)
        {
            return;
        }

        var contents = $"{VehicleCard.Plural(backup.Info.VehicleCount, "vehicle", "vehicles")} and "
            + VehicleCard.Plural(backup.Info.EntryCount, "entry", "entries");
        var confirmed = await Ui.Confirm("Replace all data?",
            $"This backup has {contents}. Importing replaces everything on this device. Export a backup first if you want to keep what's here.",
            "Replace");
        if (!confirmed)
        {
            _backup.Discard(backup);
            return;
        }

        await _backup.ImportAsync(backup);
        await Ui.Alert("Import complete", $"Restored {contents}.");
        await Ui.GoTo(Routes.Vehicles);
    });

    async Task Busy(Func<Task> action)
    {
        IsWorking = true;
        try
        {
            await Ui.Guard(action);
        }
        finally
        {
            IsWorking = false;
        }
    }
}
