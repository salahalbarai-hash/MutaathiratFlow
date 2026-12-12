using TamweelFlow.Views;

namespace TamweelFlow;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(nameof(ClientDetailsPage), typeof(ClientDetailsPage));
    }
}
