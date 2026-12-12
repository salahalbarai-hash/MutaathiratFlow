using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TamweelFlow.Data;
using TamweelFlow.Models;
using TamweelFlow.Services;
using TamweelFlow.Views;

namespace TamweelFlow.ViewModels;

/// <summary>
/// نموذج العرض لشاشة تفاصيل العميل وإدارة أقساطه الفردية.
/// </summary>
[QueryProperty(nameof(ClientId), "clientId")]
public sealed partial class ClientDetailsViewModel : BaseViewModel
{
    private readonly AppDatabase _database;
    private readonly DialogService _dialogs;
    private readonly SemaphoreSlim _loadLock = new(1, 1);

    [ObservableProperty]
    private int _clientId;

    [ObservableProperty]
    private string _clientName = string.Empty;

    [ObservableProperty]
    private string _collectorName = string.Empty;

    [ObservableProperty]
    private string _phoneNumber = string.Empty;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _paidCount;

    [ObservableProperty]
    private int _overdueCount;

    [ObservableProperty]
    private int _upcomingCount;

    [ObservableProperty]
    private bool _isEditingInstallment;

    [ObservableProperty]
    private int _editingInstallmentId;

    [ObservableProperty]
    private DateTime _editingDueDate = DateTime.Today;

    [ObservableProperty]
    private string _editingAmountText = string.Empty;

    [ObservableProperty]
    private string _editingFinancingLabel = string.Empty;

    public ObservableCollection<InstallmentDisplayItem> Installments { get; } = new();

    public ClientDetailsViewModel(AppDatabase database, DialogService dialogs)
    {
        _database = database;
        _dialogs = dialogs;
        Title = "تفاصيل العميل";
    }

    partial void OnClientIdChanged(int value)
    {
        if (value > 0)
        {
            _ = LoadDetailsAsync();
        }
    }

    [RelayCommand]
    public async Task LoadDetailsAsync()
    {
        if (ClientId <= 0)
        {
            return;
        }

        await _loadLock.WaitAsync();
        try
        {
            var client = await _database.GetClientByIdAsync(ClientId);
            if (client is null)
            {
                await _dialogs.ShowAlertAsync("تنبيه", "لم يتم العثور على العميل المطلوب.");
                await Shell.Current.GoToAsync("..");
                return;
            }

            var collectors = await _database.GetAllCollectorsAsync();
            var collector = collectors.FirstOrDefault(c => c.Id == client.CollectorId);

            ClientName = client.FullName;
            Title = client.FullName;
            CollectorName = collector is null ? "غير محدد" : collector.Name;
            PhoneNumber = client.PhoneNumber ?? string.Empty;
            Notes = client.Notes ?? string.Empty;

            var list = await _database.GetInstallmentsForClientAsync(ClientId);
            var today = DateTime.Today;

            Installments.Clear();
            int paid = 0, overdue = 0, upcoming = 0;

            foreach (var inst in list)
            {
                InstallmentStatus status;
                string statusText;

                if (inst.IsPaid)
                {
                    status = InstallmentStatus.Paid;
                    statusText = "تم السداد";
                    paid++;
                }
                else if (inst.DueDate.Date < today)
                {
                    status = InstallmentStatus.Overdue;
                    statusText = "متأخر";
                    overdue++;
                }
                else if (inst.DueDate.Date == today)
                {
                    status = InstallmentStatus.DueToday;
                    statusText = "اليوم";
                    overdue++;
                }
                else
                {
                    status = InstallmentStatus.Upcoming;
                    statusText = "قادم";
                    upcoming++;
                }

                Installments.Add(new InstallmentDisplayItem
                {
                    Model = inst,
                    Status = status,
                    StatusText = statusText
                });
            }

            TotalCount = list.Count;
            PaidCount = paid;
            OverdueCount = overdue;
            UpcomingCount = upcoming;
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحميل تفاصيل العميل.\n{ex.Message}");
        }
        finally
        {
            _loadLock.Release();
        }
    }

    [RelayCommand]
    private async Task TogglePaidAsync(InstallmentDisplayItem? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            await _database.ToggleInstallmentPaidAsync(item.Id);
            await LoadDetailsAsync();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحديث حالة السداد.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void StartEditInstallment(InstallmentDisplayItem? item)
    {
        if (item is null)
        {
            return;
        }

        EditingInstallmentId = item.Id;
        EditingDueDate = item.DueDate;
        EditingAmountText = item.Amount.HasValue ? item.Amount.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;
        EditingFinancingLabel = item.FinancingLabel ?? string.Empty;
        IsEditingInstallment = true;
    }

    [RelayCommand]
    private void CancelEditInstallment()
    {
        IsEditingInstallment = false;
        EditingInstallmentId = 0;
    }

    [RelayCommand]
    private async Task SaveEditedInstallmentAsync()
    {
        var existing = Installments.FirstOrDefault(x => x.Id == EditingInstallmentId)?.Model;
        if (existing is null)
        {
            IsEditingInstallment = false;
            return;
        }

        decimal? parsedAmount = null;
        if (!string.IsNullOrWhiteSpace(EditingAmountText))
        {
            var normalized = EditingAmountText.Trim()
                .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
                .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9')
                .Replace('٫', '.')
                .Replace(',', '.');

            if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var amt) || amt <= 0)
            {
                await _dialogs.ShowAlertAsync("تنبيه", "يرجى إدخال مبلغ صحيح.");
                return;
            }
            parsedAmount = amt;
        }

        try
        {
            existing.DueDate = EditingDueDate.Date;
            existing.Amount = parsedAmount;
            existing.FinancingLabel = string.IsNullOrWhiteSpace(EditingFinancingLabel) ? null : EditingFinancingLabel.Trim();

            await _database.SaveInstallmentAsync(existing);
            IsEditingInstallment = false;
            EditingInstallmentId = 0;
            await LoadDetailsAsync();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر حفظ التعديلات.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DeleteInstallmentAsync(InstallmentDisplayItem? item)
    {
        if (item is null)
        {
            return;
        }

        var confirmed = await _dialogs.ShowConfirmAsync(
            "تأكيد الحذف",
            $"هل أنت متأكد من حذف القسط المستحق بتاريخ {item.DueDateFormatted}؟",
            "حذف",
            "إلغاء");

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _database.DeleteInstallmentAsync(item.Id);
            await LoadDetailsAsync();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر حذف القسط.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AddInstallmentsForClientAsync()
    {
        await Shell.Current.GoToAsync($"//{nameof(AddClientInstallmentsPage)}?clientId={ClientId}");
    }

    [RelayCommand]
    private async Task DeleteClientAsync()
    {
        var confirmed = await _dialogs.ShowConfirmAsync(
            "حذف العميل",
            $"سيتم حذف العميل ({ClientName}) وجميع أقساطه نهائياً. هل تريد المتابعة؟",
            "حذف نهائي",
            "إلغاء");

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _database.DeleteClientWithInstallmentsAsync(ClientId);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر حذف العميل.\n{ex.Message}");
        }
    }
}
