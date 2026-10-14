namespace FuelTracker.Core.Data;

/// <summary>What a backup file contains, shown before the driver confirms an import.</summary>
public sealed record BackupInfo(int VehicleCount, int EntryCount, int SchemaVersion);

/// <summary>The picked file isn't a usable Fuel Tracker backup. The message is safe to show the driver.</summary>
public sealed class InvalidBackupException(string message, Exception? inner = null) : Exception(message, inner);
