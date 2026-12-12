using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TamweelFlow.Data;
using TamweelFlow.Models;
using TamweelFlow.Services;

namespace TamweelFlow.ViewModels;

/// <summary>
/// نموذج العرض لشاشة الإعدادات والمحصّلين والنسخ الاحتياطي.
/// </summary>
public sealed partial class SettingsViewModel : BaseViewModel
{
    private readonly AppDatabase _database;
    private readonly AppPreferencesService _preferences;
    private readonly IShareHelperService _shareHelper;
    private readonly DialogService _dialogs;

    [ObservableProperty]
    private string _newCollectorName = string.Empty;

    [ObservableProperty]
    private int _defaultUpcomingDays;

    public ObservableCollection<Collector> Collectors { get; } = new();

    public SettingsViewModel(
        AppDatabase database,
        AppPreferencesService preferences,
        IShareHelperService shareHelper,
        DialogService dialogs)
    {
        _database = database;
        _preferences = preferences;
        _shareHelper = shareHelper;
        _dialogs = dialogs;

        Title = "الإعدادات والمحصّلين";
        _defaultUpcomingDays = _preferences.DefaultUpcomingDays;
    }

    partial void OnDefaultUpcomingDaysChanged(int value)
    {
        var clamped = Math.Clamp(value, 1, 60);
        if (clamped != value)
        {
            DefaultUpcomingDays = clamped;
            return;
        }
        _preferences.DefaultUpcomingDays = clamped;
    }

    [RelayCommand]
    public async Task LoadSettingsAsync()
    {
        try
        {
            await _database.InitializeAsync();
            DefaultUpcomingDays = _preferences.DefaultUpcomingDays;

            var list = await _database.GetAllCollectorsAsync();
            Collectors.Clear();
            foreach (var c in list)
            {
                Collectors.Add(c);
            }
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحميل الإعدادات.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void IncrementUpcomingDays()
    {
        if (DefaultUpcomingDays < 60)
        {
            DefaultUpcomingDays++;
        }
    }

    [RelayCommand]
    private void DecrementUpcomingDays()
    {
        if (DefaultUpcomingDays > 1)
        {
            DefaultUpcomingDays--;
        }
    }

    [RelayCommand]
    private async Task AddCollectorAsync()
    {
        var name = NewCollectorName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            await _dialogs.ShowAlertAsync("تنبيه", "يرجى إدخال اسم المحصّل أولاً.");
            return;
        }

        try
        {
            await _database.SaveCollectorAsync(new Collector
            {
                Name = name,
                IsActive = true
            });
            NewCollectorName = string.Empty;
            await LoadSettingsAsync();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر إضافة المحصّل.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task RenameCollectorAsync(Collector? collector)
    {
        if (collector is null)
        {
            return;
        }

        var newName = await _dialogs.ShowPromptAsync(
            "تعديل اسم المحصّل",
            "أدخل الاسم الجديد:",
            initialValue: collector.Name,
            accept: "حفظ",
            cancel: "إلغاء");

        if (string.IsNullOrWhiteSpace(newName) || newName.Trim() == collector.Name)
        {
            return;
        }

        try
        {
            collector.Name = newName.Trim();
            await _database.SaveCollectorAsync(collector);
            await LoadSettingsAsync();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تعديل الاسم.\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task MoveCollectorUpAsync(Collector? collector)
    {
        if (collector is null)
        {
            return;
        }

        await _database.MoveCollectorOrderAsync(collector.Id, -1);
        await LoadSettingsAsync();
    }

    [RelayCommand]
    private async Task MoveCollectorDownAsync(Collector? collector)
    {
        if (collector is null)
        {
            return;
        }

        await _database.MoveCollectorOrderAsync(collector.Id, 1);
        await LoadSettingsAsync();
    }

    [RelayCommand]
    private async Task ToggleCollectorActiveAsync(Collector? collector)
    {
        if (collector is null)
        {
            return;
        }

        collector.IsActive = !collector.IsActive;
        await _database.SaveCollectorAsync(collector);
        await LoadSettingsAsync();
    }

    [RelayCommand]
    private async Task DeleteCollectorAsync(Collector? collector)
    {
        if (collector is null)
        {
            return;
        }

        var confirmed = await _dialogs.ShowConfirmAsync(
            "حذف المحصّل",
            $"هل تريد حذف المحصّل ({collector.Name})؟",
            "حذف",
            "إلغاء");

        if (!confirmed)
        {
            return;
        }

        var (deleted, message) = await _database.DeleteCollectorAsync(collector.Id);
        if (!deleted)
        {
            await _dialogs.ShowAlertAsync("تعذر الحذف", message);
            return;
        }

        await LoadSettingsAsync();
    }

    [RelayCommand]
    private async Task ExportBackupAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            var backupPath = await _database.ExportDatabaseCopyAsync();
            await _shareHelper.ShareFileAsync(backupPath, "نسخة احتياطية - إدارة المتعثرات");
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في النسخ الاحتياطي", $"تعذر تصدير قاعدة البيانات.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RestoreBackupAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "اختر ملف النسخة الاحتياطية (.db3)"
            });

            if (result is null)
            {
                return;
            }

            if (!result.FileName.EndsWith(".db3", StringComparison.OrdinalIgnoreCase))
            {
                await _dialogs.ShowAlertAsync("ملف غير صالح", "يرجى اختيار ملف قاعدة بيانات بامتداد .db3.");
                return;
            }

            var confirmed = await _dialogs.ShowConfirmAsync(
                "تأكيد الاستعادة",
                "سيتم استبدال جميع البيانات الحالية بالنسخة الاحتياطية المختارة. هل تريد المتابعة؟",
                "استعادة",
                "إلغاء");

            if (!confirmed)
            {
                return;
            }

            IsBusy = true;
            await _database.RestoreDatabaseFromFileAsync(result.FullPath);
            await LoadSettingsAsync();
            await _dialogs.ShowAlertAsync("تمت الاستعادة", "تمت استعادة قاعدة البيانات بنجاح.");
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في الاستعادة", $"تعذر استعادة النسخة الاحتياطية.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
