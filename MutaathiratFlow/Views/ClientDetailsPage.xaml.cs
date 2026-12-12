using TamweelFlow.ViewModels;

namespace TamweelFlow.Views;

public partial class ClientDetailsPage : ContentPage
{
    private readonly ClientDetailsViewModel _viewModel;

    public ClientDetailsPage(ClientDetailsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_viewModel.ClientId > 0)
        {
            await _viewModel.LoadDetailsAsync();
        }
    }
}
