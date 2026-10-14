using FuelTracker.ViewModels;

namespace FuelTracker.Views;

public partial class VehiclesPage : ContentPage
{
    readonly VehiclesViewModel _viewModel;

    public VehiclesPage(VehiclesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    async void OnVehicleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: VehicleCard card })
        {
            await _viewModel.OpenVehicle(card);
        }
    }
}
