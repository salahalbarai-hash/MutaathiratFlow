using TamweelFlow.ViewModels;

namespace TamweelFlow.Views;

public partial class ClientsManagementPage : ContentPage
{
    private readonly ClientsManagementViewModel _viewModel;

    public ClientsManagementPage(ClientsManagementViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadClientsAsync();
    }
}
