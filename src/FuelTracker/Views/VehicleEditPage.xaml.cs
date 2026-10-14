using FuelTracker.ViewModels;

namespace FuelTracker.Views;

public partial class VehicleEditPage : ContentPage
{
    readonly VehicleEditViewModel _viewModel;

    public VehicleEditPage(VehicleEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InitializeAsync();
    }
}
