using FuelTracker.Core.Data;
using FuelTracker.Core.Models;

namespace FuelTracker.Core.Tests;

public sealed class FuelDatabaseTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "fueltracker-tests-" + Guid.NewGuid().ToString("N"));

    public FuelDatabaseTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        SQLite.SQLiteAsyncConnection.ResetPool();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A pooled connection may still hold a file on Windows; temp cleanup can wait.
        }
    }

    string PathFor(string name) => Path.Combine(_folder, name);

    static async Task<Vehicle> AddVehicleAsync(FuelDatabase db, string name = "Daily")
    {
        var vehicle = new Vehicle
        {
            Name = name,
            Year = 2022,
            Make = "Hyundai",
            Model = "Ioniq 5",
            Vin = "KM8KRDAF1NU000000",
            LicensePlate = "ABC123",
            Powertrain = Powertrain.PlugInHybrid,
        };
        await db.SaveVehicleAsync(vehicle);
        return vehicle;
    }

    [Fact]
    public async Task Saves_and_reads_vehicles_and_entries()
    {
        var db = new FuelDatabase(PathFor("app.db3"));
        var vehicle = await AddVehicleAsync(db);
        await db.SaveEntryAsync(new LogEntry
        {
            VehicleId = vehicle.Id,
            Kind = EntryKind.Charge,
            Date = new DateTime(2026, 10, 1),
            Odometer = 12000,
            Quantity = 42.5,
            PricePerUnit = 0.135m,
            TotalCost = 5.74m,
            ChargerType = ChargerType.HomeLevel2,
            StartPercent = 20,
            EndPercent = 80,
        });

        var savedVehicle = await db.GetVehicleAsync(vehicle.Id);
        var entry = Assert.Single(await db.GetEntriesAsync(vehicle.Id));

        Assert.Equal("KM8KRDAF1NU000000", savedVehicle!.Vin);
        Assert.Equal(Powertrain.PlugInHybrid, savedVehicle.Powertrain);
        Assert.Equal(ChargerType.HomeLevel2, entry.ChargerType);
        Assert.Equal(5.74m, entry.TotalCost);
        Assert.Equal(80, entry.EndPercent);
        Assert.Null(entry.Location);
    }

    [Fact]
    public async Task Saves_service_entries()
    {
        var db = new FuelDatabase(PathFor("app.db3"));
        var vehicle = await AddVehicleAsync(db);
        await db.SaveEntryAsync(new LogEntry
        {
            VehicleId = vehicle.Id,
            Kind = EntryKind.Service,
            ServiceType = ServiceType.OilChange,
            Date = new DateTime(2026, 11, 1),
            Odometer = 15000,
            TotalCost = 64.99m,
            Location = "Quick Lube",
        });

        var entry = Assert.Single(await db.GetEntriesAsync(vehicle.Id));

        Assert.Equal(EntryKind.Service, entry.Kind);
        Assert.Equal(ServiceType.OilChange, entry.ServiceType);
        Assert.Equal(64.99m, entry.TotalCost);
    }

    [Fact]
    public async Task Vehicles_keep_separate_entries_and_delete_cascades()
    {
        var db = new FuelDatabase(PathFor("app.db3"));
        var first = await AddVehicleAsync(db, "First");
        var second = await AddVehicleAsync(db, "Second");
        await db.SaveEntryAsync(new LogEntry { VehicleId = first.Id, Odometer = 1, Quantity = 1 });
        await db.SaveEntryAsync(new LogEntry { VehicleId = second.Id, Odometer = 2, Quantity = 2 });

        await db.DeleteVehicleAsync(first.Id);

        Assert.Equal(["Second"], (await db.GetVehiclesAsync()).Select(v => v.Name));
        Assert.Equal(0, await db.CountEntriesAsync(first.Id));
        Assert.Equal(1, await db.CountEntriesAsync(second.Id));
    }

    [Fact]
    public async Task Export_then_import_restores_data()
    {
        var source = new FuelDatabase(PathFor("source.db3"));
        var vehicle = await AddVehicleAsync(source, "Exported");
        await source.SaveEntryAsync(new LogEntry { VehicleId = vehicle.Id, Odometer = 500, Quantity = 9.5 });
        var backup = PathFor("backup.db");
        await source.ExportToAsync(backup);

        var target = new FuelDatabase(PathFor("target.db3"));
        await AddVehicleAsync(target, "Replaced");
        var info = await FuelDatabase.InspectBackupAsync(backup);
        await target.ImportFromAsync(backup);

        Assert.Equal(new BackupInfo(1, 1, FuelDatabase.SchemaVersion), info);
        var restored = Assert.Single(await target.GetVehiclesAsync());
        Assert.Equal("Exported", restored.Name);
        Assert.Equal(9.5, Assert.Single(await target.GetEntriesAsync(restored.Id)).Quantity);
        Assert.True(File.Exists(PathFor("target.db3.before-import")));
    }

    [Fact]
    public async Task Inspect_rejects_files_that_are_not_sqlite()
    {
        var path = PathFor("notes.txt");
        await File.WriteAllTextAsync(path, "not a database");

        var error = await Assert.ThrowsAsync<InvalidBackupException>(() => FuelDatabase.InspectBackupAsync(path));
        Assert.Contains("isn't a Fuel Tracker backup", error.Message);
    }

    [Fact]
    public async Task Inspect_rejects_other_sqlite_databases()
    {
        var path = PathFor("other.db");
        using (var other = new SQLite.SQLiteConnection(path))
        {
            other.Execute("CREATE TABLE Something (Id INTEGER)");
        }

        await Assert.ThrowsAsync<InvalidBackupException>(() => FuelDatabase.InspectBackupAsync(path));
    }

    [Fact]
    public async Task Import_of_invalid_file_leaves_data_alone()
    {
        var db = new FuelDatabase(PathFor("app.db3"));
        await AddVehicleAsync(db, "Keep me");
        var path = PathFor("bad.db");
        await File.WriteAllBytesAsync(path, new byte[64]);

        await Assert.ThrowsAsync<InvalidBackupException>(() => db.ImportFromAsync(path));

        Assert.Equal("Keep me", Assert.Single(await db.GetVehiclesAsync()).Name);
    }

    [Fact]
    public async Task Changing_units_can_convert_existing_entries()
    {
        var db = new FuelDatabase(PathFor("app.db3"));
        var vehicle = await AddVehicleAsync(db);
        await db.SaveEntryAsync(new LogEntry
        {
            VehicleId = vehicle.Id, Kind = EntryKind.Fuel, Odometer = 100, Quantity = 10, PricePerUnit = 3.785m,
        });
        await db.SaveEntryAsync(new LogEntry
        {
            VehicleId = vehicle.Id, Kind = EntryKind.Charge, Odometer = 200, Quantity = 30, PricePerUnit = 0.15m,
        });

        vehicle.DistanceUnit = DistanceUnit.Kilometers;
        vehicle.VolumeUnit = VolumeUnit.Liters;
        await db.SaveVehicleConvertingEntriesAsync(vehicle, DistanceUnit.Miles, VolumeUnit.UsGallons);

        var entries = await db.GetEntriesAsync(vehicle.Id);
        var fuel = entries.Single(e => e.Kind == EntryKind.Fuel);
        var charge = entries.Single(e => e.Kind == EntryKind.Charge);
        Assert.Equal(160.9, fuel.Odometer);
        Assert.Equal(37.854, fuel.Quantity);
        Assert.Equal(1.000m, fuel.PricePerUnit);
        Assert.Equal(321.9, charge.Odometer);
        Assert.Equal(30, charge.Quantity);
        Assert.Equal(0.15m, charge.PricePerUnit);
        Assert.Equal(DistanceUnit.Kilometers, (await db.GetVehicleAsync(vehicle.Id))!.DistanceUnit);
    }
}
