using TamweelFlow.ViewModels;

namespace TamweelFlow.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadSettingsAsync();
    }

    private void CollectorActiveSwitch_Toggled(object? sender, ToggledEventArgs e)
    {
        if (sender is Switch sw &&
            sw.BindingContext is Models.Collector collector &&
            e.Value != collector.IsActive)
        {
            _viewModel.ToggleCollectorActiveCommand.Execute(collector);
        }
    }
}
