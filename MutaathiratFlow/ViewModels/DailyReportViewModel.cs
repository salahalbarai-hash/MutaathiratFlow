using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TamweelFlow.Data;
using TamweelFlow.Models;
using TamweelFlow.Services;
using TamweelFlow.Views;

namespace TamweelFlow.ViewModels;

/// <summary>
/// نموذج العرض للشاشة الرئيسية: التقرير اليومي التفاعلي والتصدير إلى PDF و PNG (واتساب).
/// </summary>
public sealed partial class DailyReportViewModel : BaseViewModel
{
    private readonly AppDatabase _database;
    private readonly ReportBuilderService _reportBuilder;
    private readonly IReportExportService _exportService;
    private readonly IShareHelperService _shareHelper;
    private readonly AppPreferencesService _preferences;
    private readonly DialogService _dialogs;

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private bool _isInitializing;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private DateTime _referenceDate = DateTime.Today;

    [ObservableProperty]
    private int _upcomingDays;

    [ObservableProperty]
    private DailyReportData? _reportData;

    [ObservableProperty]
    private int _overdueClientsCount;

    [ObservableProperty]
    private int _upcomingClientsCount;

    [ObservableProperty]
    private bool _hasActiveCollectors;

    public DailyReportViewModel(
        AppDatabase database,
        ReportBuilderService reportBuilder,
        IReportExportService exportService,
        IShareHelperService shareHelper,
        AppPreferencesService preferences,
        DialogService dialogs)
    {
        _database = database;
        _reportBuilder = reportBuilder;
        _exportService = exportService;
        _shareHelper = shareHelper;
        _preferences = preferences;
        _dialogs = dialogs;

        Title = "التقرير اليومي";
        _isInitializing = true;
        _upcomingDays = _preferences.DefaultUpcomingDays;
        _isInitializing = false;
    }

    partial void OnReferenceDateChanged(DateTime value)
    {
        if (!_isInitializing)
        {
            _ = LoadReportAsync();
        }
    }

    partial void OnUpcomingDaysChanged(int value)
    {
        if (_isInitializing)
        {
            return;
        }

        var clamped = Math.Clamp(value, 1, 60);
        if (clamped != value)
        {
            UpcomingDays = clamped;
            return;
        }

        _ = LoadReportAsync();
    }

    public void SyncDefaultUpcomingDaysIfNeeded()
    {
        var pref = _preferences.DefaultUpcomingDays;
        if (UpcomingDays != pref && ReportData is null)
        {
            _isInitializing = true;
            UpcomingDays = pref;
            _isInitializing = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            await LoadReportAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    public async Task LoadReportAsync()
    {
        await _loadLock.WaitAsync();
        try
        {
            await _database.InitializeAsync();
            var data = await _reportBuilder.BuildDailyReportAsync(ReferenceDate, UpcomingDays);
            ReportData = data;
            OverdueClientsCount = data.OverdueSection.TotalEntriesCount;
            UpcomingClientsCount = data.UpcomingSection.TotalEntriesCount;
            HasActiveCollectors = data.ActiveCollectors.Count > 0;
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في تحميل التقرير", $"تعذر تحميل بيانات التقرير اليومي.\n{ex.Message}");
        }
        finally
        {
            _loadLock.Release();
        }
    }

    [RelayCommand]
    private void SetToday()
    {
        ReferenceDate = DateTime.Today;
    }

    [RelayCommand]
    private void IncrementUpcomingDays()
    {
        if (UpcomingDays < 60)
        {
            UpcomingDays++;
        }
    }

    [RelayCommand]
    private void DecrementUpcomingDays()
    {
        if (UpcomingDays > 1)
        {
            UpcomingDays--;
        }
    }

    [RelayCommand]
    private async Task OnCellTappedAsync(ReportCellEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        try
        {
            if (entry.SourceInstallments.Count == 1)
            {
                var inst = entry.SourceInstallments[0];
                var label = string.IsNullOrWhiteSpace(inst.FinancingLabel) ? "القسط" : inst.FinancingLabel;
                var amountPart = inst.Amount.HasValue ? $"\nالمبلغ: {inst.Amount.Value:N2}" : string.Empty;
                var action = await _dialogs.ShowActionSheetAsync(
                    $"{entry.ClientName}\n{label} - تاريخ الاستحقاق: {inst.DueDate:yyyy/MM/dd}{amountPart}",
                    "إلغاء",
                    null,
                    "تم السداد",
                    "عرض تفاصيل العميل");

                if (action == "تم السداد")
                {
                    await _database.MarkInstallmentsPaidAsync(new[] { inst.Id });
                    await LoadReportAsync();
                }
                else if (action == "عرض تفاصيل العميل")
                {
                    await Shell.Current.GoToAsync($"{nameof(ClientDetailsPage)}?clientId={entry.ClientId}");
                }
            }
            else
            {
                var options = entry.SourceInstallments
                    .Select(i =>
                    {
                        var lbl = string.IsNullOrWhiteSpace(i.FinancingLabel) ? "قسط" : i.FinancingLabel;
                        return $"تسديد: {lbl} ({i.DueDate:yyyy/MM/dd})";
                    })
                    .ToList();
                var markAllOption = $"تسديد جميع الأقساط المستحقة ({entry.SourceInstallments.Count})";
                options.Add(markAllOption);
                options.Add("عرض تفاصيل العميل");

                var choice = await _dialogs.ShowActionSheetAsync(
                    $"{entry.ClientName} ({entry.SourceInstallments.Count} أقساط مستحقة)",
                    "إلغاء",
                    null,
                    options.ToArray());

                if (string.IsNullOrEmpty(choice) || choice == "إلغاء")
                {
                    return;
                }

                if (choice == markAllOption)
                {
                    await _database.MarkInstallmentsPaidAsync(entry.InstallmentIds);
                    await LoadReportAsync();
                }
                else if (choice == "عرض تفاصيل العميل")
                {
                    await Shell.Current.GoToAsync($"{nameof(ClientDetailsPage)}?clientId={entry.ClientId}");
                }
                else
                {
                    var selectedIdx = options.IndexOf(choice);
                    if (selectedIdx >= 0 && selectedIdx < entry.SourceInstallments.Count)
                    {
                        await _database.MarkInstallmentsPaidAsync(new[] { entry.SourceInstallments[selectedIdx].Id });
                        await LoadReportAsync();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحديث حالة السداد.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            var data = ReportData ?? await _reportBuilder.BuildDailyReportAsync(ReferenceDate, UpcomingDays);
            var pdfPath = await _exportService.GeneratePdfAsync(data);
            await _shareHelper.OpenPdfAsync(pdfPath);
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في تصدير PDF", $"تعذر إنشاء أو فتح ملف PDF.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ShareWhatsAppImageAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            var data = ReportData ?? await _reportBuilder.BuildDailyReportAsync(ReferenceDate, UpcomingDays);
            var pngPath = await _exportService.GeneratePngAsync(data);
            await _shareHelper.ShareReportImageAsync(
                pngPath,
                $"تقرير مواعيد السداد - {data.ReferenceDate:yyyy/MM/dd}");
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في مشاركة الصورة", $"تعذر إنشاء أو مشاركة صورة التقرير.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
