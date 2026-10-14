using FuelTracker.Views;

namespace FuelTracker;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(Routes.VehicleDetail, typeof(VehicleDetailPage));
        Routing.RegisterRoute(Routes.VehicleEdit, typeof(VehicleEditPage));
        Routing.RegisterRoute(Routes.Entries, typeof(EntriesPage));
        Routing.RegisterRoute(Routes.EntryEdit, typeof(EntryEditPage));
    }
}
