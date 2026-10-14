using FuelTracker.ViewModels;

namespace FuelTracker.Views;

public partial class EntriesPage : ContentPage
{
    readonly EntriesViewModel _viewModel;

    public EntriesPage(EntriesViewModel viewModel)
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
