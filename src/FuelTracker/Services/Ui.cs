namespace FuelTracker.Services;

/// <summary>Alerts and navigation through the current Shell.</summary>
public static class Ui
{
    public static Task Alert(string title, string message) =>
        Shell.Current.DisplayAlertAsync(title, message, "OK");

    public static Task<bool> Confirm(string title, string message, string accept, string cancel = "Cancel") =>
        Shell.Current.DisplayAlertAsync(title, message, accept, cancel);

    /// <summary>Returns the chosen option, or null if the driver cancels.</summary>
    public static async Task<string?> Choose(string title, params string[] options)
    {
        var choice = await Shell.Current.DisplayActionSheetAsync(title, "Cancel", null, options);
        return options.Contains(choice) ? choice : null;
    }

    public static Task GoTo(string route) => Shell.Current.GoToAsync(route);

    public static Task GoBack() => Shell.Current.GoToAsync("..");

    /// <summary>Runs an action and shows any error instead of crashing.</summary>
    public static async Task Guard(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            await Alert("Something went wrong", ex.Message);
        }
    }
}
