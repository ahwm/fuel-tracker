using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using FuelTracker.Core.Data;
using FuelTracker.Services;
using FuelTracker.ViewModels;
using FuelTracker.Views;

namespace FuelTracker;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit();

        builder.Services.AddSingleton(_ =>
            new FuelDatabase(Path.Combine(FileSystem.AppDataDirectory, "fueltracker.db3")));
        builder.Services.AddSingleton(FileSaver.Default);
        builder.Services.AddSingleton<AppSettings>();
        builder.Services.AddSingleton<BackupService>();

        builder.Services.AddTransient<VehiclesPage>();
        builder.Services.AddTransient<VehiclesViewModel>();
        builder.Services.AddTransient<VehicleDetailPage>();
        builder.Services.AddTransient<VehicleDetailViewModel>();
        builder.Services.AddTransient<VehicleEditPage>();
        builder.Services.AddTransient<VehicleEditViewModel>();
        builder.Services.AddTransient<EntriesPage>();
        builder.Services.AddTransient<EntriesViewModel>();
        builder.Services.AddTransient<EntryEditPage>();
        builder.Services.AddTransient<EntryEditViewModel>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<SettingsViewModel>();

        return builder.Build();
    }
}
