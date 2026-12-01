using System.Text;
using FuelTracker.Core.Formatting;
using FuelTracker.Core.Models;
using SQLite;

namespace FuelTracker.Core.Data;

/// <summary>The app's single on-device SQLite database.</summary>
public sealed class FuelDatabase(string databasePath)
{
    /// <summary>
    /// Stored in PRAGMA user_version. Bump when older app versions can't read the data correctly,
    /// so they refuse the backup instead. 2 added service entries.
    /// </summary>
    public const int SchemaVersion = 2;

    const SQLiteOpenFlags OpenFlags = SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex;
    static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    readonly SemaphoreSlim _gate = new(1, 1);
    SQLiteAsyncConnection? _connection;

    public string DatabasePath { get; } = databasePath;

    // Vehicles

    public async Task<List<Vehicle>> GetVehiclesAsync()
    {
        var connection = await GetConnectionAsync();
        var vehicles = await connection.Table<Vehicle>().ToListAsync();
        return vehicles.OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<Vehicle?> GetVehicleAsync(int id)
    {
        var connection = await GetConnectionAsync();
        return await connection.FindAsync<Vehicle>(id);
    }

    public async Task SaveVehicleAsync(Vehicle vehicle)
    {
        var connection = await GetConnectionAsync();
        if (vehicle.Id == 0)
        {
            await connection.InsertAsync(vehicle);
        }
        else
        {
            await connection.UpdateAsync(vehicle);
        }
    }

    public async Task DeleteVehicleAsync(int id)
    {
        var connection = await GetConnectionAsync();
        await connection.RunInTransactionAsync(db =>
        {
            db.Execute("DELETE FROM Entries WHERE VehicleId = ?", id);
            db.Delete<Vehicle>(id);
        });
    }

    /// <summary>
    /// Saves the vehicle with its new units and converts its existing entries from the old units,
    /// so the stored numbers keep their meaning.
    /// </summary>
    public async Task SaveVehicleConvertingEntriesAsync(Vehicle vehicle, DistanceUnit fromDistance, VolumeUnit fromVolume)
    {
        var distanceFactor = Units.DistanceFactor(fromDistance, vehicle.DistanceUnit);
        var volumeFactor = Units.VolumeFactor(fromVolume, vehicle.VolumeUnit);

        var connection = await GetConnectionAsync();
        await connection.RunInTransactionAsync(db =>
        {
            var entries = db.Table<LogEntry>().Where(e => e.VehicleId == vehicle.Id).ToList();
            foreach (var entry in entries)
            {
                entry.Odometer = Math.Round(entry.Odometer * distanceFactor, 1);
                if (entry.Kind == EntryKind.Fuel)
                {
                    entry.Quantity = Math.Round(entry.Quantity * volumeFactor, 3);
                    if (entry.PricePerUnit is decimal price)
                    {
                        entry.PricePerUnit = Math.Round(price / (decimal)volumeFactor, 3);
                    }
                }
            }

            db.UpdateAll(entries, runInTransaction: false);
            db.Update(vehicle);
        });
    }

    // Entries

    /// <summary>Newest first.</summary>
    public async Task<List<LogEntry>> GetEntriesAsync(int vehicleId)
    {
        var connection = await GetConnectionAsync();
        var entries = await connection.Table<LogEntry>().Where(e => e.VehicleId == vehicleId).ToListAsync();
        return entries
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.Odometer)
            .ThenByDescending(e => e.Id)
            .ToList();
    }

    public async Task<int> CountEntriesAsync(int vehicleId)
    {
        var connection = await GetConnectionAsync();
        return await connection.Table<LogEntry>().Where(e => e.VehicleId == vehicleId).CountAsync();
    }

    public async Task<LogEntry?> GetEntryAsync(int id)
    {
        var connection = await GetConnectionAsync();
        return await connection.FindAsync<LogEntry>(id);
    }

    public async Task SaveEntryAsync(LogEntry entry)
    {
        var connection = await GetConnectionAsync();
        if (entry.Id == 0)
        {
            await connection.InsertAsync(entry);
        }
        else
        {
            await connection.UpdateAsync(entry);
        }
    }

    public async Task DeleteEntryAsync(int id)
    {
        var connection = await GetConnectionAsync();
        await connection.DeleteAsync<LogEntry>(id);
    }

    // Backup

    /// <summary>Writes a clean, self-contained copy of the database to <paramref name="destinationPath"/>.</summary>
    public async Task ExportToAsync(string destinationPath)
    {
        var connection = await GetConnectionAsync();
        await _gate.WaitAsync();
        try
        {
            await VacuumIntoAsync(connection, destinationPath);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Replaces all data with the backup at <paramref name="sourcePath"/>. The current database is
    /// kept next to the live one with a ".before-import" suffix in case something goes wrong.
    /// </summary>
    public async Task ImportFromAsync(string sourcePath)
    {
        await InspectBackupAsync(sourcePath);

        await _gate.WaitAsync();
        try
        {
            if (_connection is not null)
            {
                await VacuumIntoAsync(_connection, DatabasePath + ".before-import");
                await _connection.CloseAsync();
                _connection = null;
            }

            File.Copy(sourcePath, DatabasePath, overwrite: true);
            foreach (var suffix in new[] { "-journal", "-wal", "-shm" })
            {
                File.Delete(DatabasePath + suffix);
            }
        }
        finally
        {
            _gate.Release();
        }

        // Reopening adds any columns the backup's older schema is missing.
        await GetConnectionAsync();
    }

    /// <summary>Checks that a file is a readable Fuel Tracker backup and counts what's in it.</summary>
    /// <exception cref="InvalidBackupException">The file can't be imported.</exception>
    public static Task<BackupInfo> InspectBackupAsync(string path) => Task.Run(() =>
    {
        const string notABackup = "This file isn't a Fuel Tracker backup.";

        var header = new byte[SqliteHeader.Length];
        using (var stream = File.OpenRead(path))
        {
            if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length
                || !header.AsSpan().SequenceEqual(SqliteHeader))
            {
                throw new InvalidBackupException(notABackup);
            }
        }

        try
        {
            using var db = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly);
            var tables = db.QueryScalars<string>("SELECT name FROM sqlite_master WHERE type = 'table'");
            if (!tables.Contains("Vehicles") || !tables.Contains("Entries"))
            {
                throw new InvalidBackupException(notABackup);
            }

            var version = db.ExecuteScalar<int>("PRAGMA user_version");
            if (version > SchemaVersion)
            {
                throw new InvalidBackupException(
                    "This backup was made by a newer version of Fuel Tracker. Update the app and try again.");
            }

            if (db.ExecuteScalar<string>("PRAGMA quick_check") != "ok")
            {
                throw new InvalidBackupException("This backup file is damaged and can't be imported.");
            }

            return new BackupInfo(
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM Vehicles"),
                db.ExecuteScalar<int>("SELECT COUNT(*) FROM Entries"),
                version);
        }
        catch (SQLiteException ex)
        {
            throw new InvalidBackupException(notABackup, ex);
        }
    });

    async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_connection is { } existing)
        {
            return existing;
        }

        await _gate.WaitAsync();
        try
        {
            if (_connection is null)
            {
                var connection = new SQLiteAsyncConnection(DatabasePath, OpenFlags);
                await connection.CreateTableAsync<Vehicle>();
                await connection.CreateTableAsync<LogEntry>();
                await connection.ExecuteAsync($"PRAGMA user_version = {SchemaVersion}");
                _connection = connection;
            }

            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    static async Task VacuumIntoAsync(SQLiteAsyncConnection connection, string destinationPath)
    {
        File.Delete(destinationPath);
        await connection.ExecuteAsync("VACUUM INTO ?", destinationPath);
    }
}
