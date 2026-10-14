using FuelTracker.ViewModels;

namespace FuelTracker.Views;

public partial class EntryEditPage : ContentPage
{
    readonly EntryEditViewModel _viewModel;

    public EntryEditPage(EntryEditViewModel viewModel)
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
