using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using TamweelFlow.Data;
using TamweelFlow.Services;
using TamweelFlow.ViewModels;
using TamweelFlow.Views;

namespace TamweelFlow;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Cairo-Regular.ttf", "CairoRegular");
                fonts.AddFont("Cairo-Bold.ttf", "CairoBold");
            });

        // خدمات البيانات والأعمال
        builder.Services.AddSingleton<AppDatabase>();
        builder.Services.AddSingleton<AppPreferencesService>();
        builder.Services.AddSingleton<DialogService>();
        builder.Services.AddSingleton<ReportBuilderService>();

#if ANDROID
        builder.Services.AddSingleton<IReportExportService, Platforms.Android.AndroidReportExportService>();
        builder.Services.AddSingleton<IShareHelperService, Platforms.Android.AndroidShareHelperService>();
#endif

        // نماذج العرض (ViewModels)
        builder.Services.AddTransient<DailyReportViewModel>();
        builder.Services.AddTransient<AddClientInstallmentsViewModel>();
        builder.Services.AddTransient<ClientsManagementViewModel>();
        builder.Services.AddTransient<ClientDetailsViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        // الصفحات (Views)
        builder.Services.AddTransient<DailyReportPage>();
        builder.Services.AddTransient<AddClientInstallmentsPage>();
        builder.Services.AddTransient<ClientsManagementPage>();
        builder.Services.AddTransient<ClientDetailsPage>();
        builder.Services.AddTransient<SettingsPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
