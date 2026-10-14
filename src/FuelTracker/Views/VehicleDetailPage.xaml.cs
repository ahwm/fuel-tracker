using FuelTracker.ViewModels;

namespace FuelTracker.Views;

public partial class VehicleDetailPage : ContentPage
{
    readonly VehicleDetailViewModel _viewModel;

    public VehicleDetailPage(VehicleDetailViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    async void OnEntryTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: EntryRow row })
        {
            await _viewModel.OpenEntry(row);
        }
    }
}
