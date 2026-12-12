using TamweelFlow.ViewModels;

namespace TamweelFlow.Views;

public partial class DailyReportPage : ContentPage
{
    private readonly DailyReportViewModel _viewModel;

    public DailyReportPage(DailyReportViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.SyncDefaultUpcomingDaysIfNeeded();
        await _viewModel.LoadReportAsync();
    }
}
