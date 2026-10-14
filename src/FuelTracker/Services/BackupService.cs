using CommunityToolkit.Maui.Storage;
using FuelTracker.Core.Data;

namespace FuelTracker.Services;

/// <summary>A backup the driver picked, copied into the app's cache and checked.</summary>
public sealed record PickedBackup(string Path, BackupInfo Info);

/// <summary>Moves the database in and out of the app through the system file pickers.</summary>
public sealed class BackupService(FuelDatabase database, IFileSaver fileSaver)
{
    // SQLite files have no standard type on either platform, so allow any file and check it after picking.
    static readonly FilePickerFileType AnyFile = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.iOS] = ["public.data"],
        [DevicePlatform.Android] = ["*/*"],
    });

    /// <summary>Shows the system "save to" sheet (Files on iOS, the document picker on Android).</summary>
    public async Task<FileSaverResult> ExportAsync(CancellationToken cancellationToken = default)
    {
        var fileName = $"FuelTracker-backup-{DateTime.Now:yyyy-MM-dd}.db";
        var tempPath = Path.Combine(FileSystem.CacheDirectory, fileName);
        await database.ExportToAsync(tempPath);
        try
        {
            await using var stream = File.OpenRead(tempPath);
            return await fileSaver.SaveAsync(fileName, stream, cancellationToken);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    /// <summary>Lets the driver choose a backup. Returns null if they cancel.</summary>
    /// <exception cref="InvalidBackupException">The chosen file can't be imported.</exception>
    public async Task<PickedBackup?> PickBackupAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Choose a Fuel Tracker backup",
            FileTypes = AnyFile,
        });
        if (file is null)
        {
            return null;
        }

        var tempPath = Path.Combine(FileSystem.CacheDirectory, $"import-{Guid.NewGuid():N}.db");
        try
        {
            await using (var source = await file.OpenReadAsync())
            await using (var target = File.Create(tempPath))
            {
                await source.CopyToAsync(target);
            }

            return new PickedBackup(tempPath, await FuelDatabase.InspectBackupAsync(tempPath));
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    public async Task ImportAsync(PickedBackup backup)
    {
        try
        {
            await database.ImportFromAsync(backup.Path);
        }
        finally
        {
            Discard(backup);
        }
    }

    public void Discard(PickedBackup backup) => TryDelete(backup.Path);

    static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // The OS clears the cache folder on its own.
        }
    }
}
