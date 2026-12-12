using TamweelFlow.ViewModels;

namespace TamweelFlow.Views;

public partial class AddClientInstallmentsPage : ContentPage
{
    private readonly AddClientInstallmentsViewModel _viewModel;

    public AddClientInstallmentsPage(AddClientInstallmentsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadLookupsAsync();
    }
}
