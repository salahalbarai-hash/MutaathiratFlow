using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TamweelFlow.Data;
using TamweelFlow.Models;
using TamweelFlow.Services;

namespace TamweelFlow.ViewModels;

public sealed partial class ScheduledInstallmentDraft : ObservableObject
{
    [ObservableProperty]
    private int _installmentNumber;

    [ObservableProperty]
    private DateTime _dueDate;

    [ObservableProperty]
    private string _amountText = string.Empty;
}

public sealed record ClientSuggestionItem(Client Client, string CollectorName)
{
    public string FullName => Client.FullName;
}

/// <summary>
/// نموذج العرض لشاشة إضافة عميل وأقساط مع الإكمال التلقائي لأسماء العملاء الحاليين ومعاينة التواريخ قبل الحفظ.
/// </summary>
[QueryProperty(nameof(PreselectedClientId), "clientId")]
public sealed partial class AddClientInstallmentsViewModel : BaseViewModel
{
    private readonly AppDatabase _database;
    private readonly DialogService _dialogs;
    private readonly SemaphoreSlim _loadLock = new(1, 1);

    private List<Client> _allClients = new();
    private Dictionary<int, string> _collectorNames = new();
    private bool _isSettingClientNameProgrammatically;

    [ObservableProperty]
    private int _preselectedClientId;

    [ObservableProperty]
    private string _clientName = string.Empty;

    [ObservableProperty]
    private Collector? _selectedCollector;

    public string SelectedCollectorDisplay => SelectedCollector?.Name ?? "اختر المحصّل";

    [ObservableProperty]
    private Client? _selectedExistingClient;

    [ObservableProperty]
    private bool _hasSelectedExistingClient;

    [ObservableProperty]
    private string _selectedClientCollectorText = string.Empty;

    [ObservableProperty]
    private bool _showSuggestions;

    [ObservableProperty]
    private DateTime _firstDueDate = DateTime.Today;

    [ObservableProperty]
    private int _installmentsCount = 6;

    [ObservableProperty]
    private string _amountText = string.Empty;

    public ObservableCollection<Collector> Collectors { get; } = new();
    public ObservableCollection<ClientSuggestionItem> FilteredSuggestions { get; } = new();
    public ObservableCollection<ScheduledInstallmentDraft> PreviewInstallments { get; } = new();

    public AddClientInstallmentsViewModel(AppDatabase database, DialogService dialogs)
    {
        _database = database;
        _dialogs = dialogs;
        Title = "إضافة عميل / أقساط";
        RebuildSchedulePreview();
    }

    partial void OnPreselectedClientIdChanged(int value)
    {
        if (value > 0)
        {
            _ = LoadLookupsAndSelectClientAsync(value);
        }
    }

    partial void OnClientNameChanged(string value)
    {
        if (_isSettingClientNameProgrammatically)
        {
            return;
        }

        // إذا عدّل المستخدم الاسم بعد اختيار عميل حالي، نعود لوضع الإدخال والبحث التلقائي
        if (SelectedExistingClient is not null)
        {
            SelectedExistingClient = null;
        }

        UpdateSuggestions(value);
    }

    partial void OnSelectedExistingClientChanged(Client? value)
    {
        if (value is null)
        {
            HasSelectedExistingClient = false;
            SelectedClientCollectorText = string.Empty;
            return;
        }

        HasSelectedExistingClient = true;
        var colName = _collectorNames.TryGetValue(value.CollectorId, out var name) ? name : "غير محدد";
        SelectedClientCollectorText = $"عميل حالي — المحصّل: {colName}";
    }

    partial void OnSelectedCollectorChanged(Collector? value)
    {
        OnPropertyChanged(nameof(SelectedCollectorDisplay));
    }

    partial void OnFirstDueDateChanged(DateTime value) => RebuildSchedulePreview();

    partial void OnInstallmentsCountChanged(int value)
    {
        var clamped = Math.Clamp(value, 1, 60);
        if (clamped != value)
        {
            InstallmentsCount = clamped;
            return;
        }
        RebuildSchedulePreview();
    }

    partial void OnAmountTextChanged(string value)
    {
        foreach (var item in PreviewInstallments)
        {
            item.AmountText = value;
        }
    }

    [RelayCommand]
    public async Task LoadLookupsAsync()
    {
        await LoadLookupsAndSelectClientAsync(PreselectedClientId);
    }

    private async Task LoadLookupsAndSelectClientAsync(int targetClientId)
    {
        await _loadLock.WaitAsync();
        try
        {
            await _database.InitializeAsync();

            var allDbCollectors = await _database.GetAllCollectorsAsync();
            _collectorNames = allDbCollectors.ToDictionary(c => c.Id, c => c.Name);

            var activeCollectors = allDbCollectors.Where(c => c.IsActive).ToList();
            var collectorChoices = activeCollectors.Count > 0 ? activeCollectors : allDbCollectors;

            var prevCollectorId = SelectedCollector?.Id;
            Collectors.Clear();
            foreach (var c in collectorChoices)
            {
                Collectors.Add(c);
            }

            SelectedCollector = prevCollectorId.HasValue
                ? Collectors.FirstOrDefault(c => c.Id == prevCollectorId.Value) ?? Collectors.FirstOrDefault()
                : Collectors.FirstOrDefault();

            _allClients = await _database.GetAllClientsAsync();

            if (targetClientId > 0)
            {
                var found = _allClients.FirstOrDefault(c => c.Id == targetClientId);
                if (found is not null)
                {
                    ApplySelectedExistingClient(found);
                }
            }
            else if (SelectedExistingClient is not null)
            {
                var refreshed = _allClients.FirstOrDefault(c => c.Id == SelectedExistingClient.Id);
                if (refreshed is null)
                {
                    SelectedExistingClient = null;
                }
                else
                {
                    SelectedExistingClient = refreshed;
                }
            }
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحميل قائمة المحصّلين والعملاء.\n{ex.Message}");
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private void UpdateSuggestions(string? queryText)
    {
        var query = queryText?.Trim() ?? string.Empty;
        FilteredSuggestions.Clear();

        if (string.IsNullOrEmpty(query))
        {
            ShowSuggestions = false;
            return;
        }

        var matches = _allClients
            .Where(c => c.FullName.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(c => c.FullName.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(c => c.FullName, StringComparer.CurrentCulture)
            .Take(8)
            .ToList();

        foreach (var client in matches)
        {
            var collectorName = _collectorNames.TryGetValue(client.CollectorId, out var cName) ? cName : "غير محدد";
            FilteredSuggestions.Add(new ClientSuggestionItem(client, collectorName));
        }

        ShowSuggestions = FilteredSuggestions.Count > 0;
    }

    private void ApplySelectedExistingClient(Client client)
    {
        _isSettingClientNameProgrammatically = true;
        try
        {
            SelectedExistingClient = client;
            ClientName = client.FullName;
            ShowSuggestions = false;
            FilteredSuggestions.Clear();
        }
        finally
        {
            _isSettingClientNameProgrammatically = false;
        }
    }

    [RelayCommand]
    private void SelectSuggestedClient(ClientSuggestionItem? suggestion)
    {
        if (suggestion is null)
        {
            return;
        }

        ApplySelectedExistingClient(suggestion.Client);
    }

    [RelayCommand]
    private void ClearSelectedClient()
    {
        _isSettingClientNameProgrammatically = true;
        try
        {
            SelectedExistingClient = null;
            ClientName = string.Empty;
            ShowSuggestions = false;
            FilteredSuggestions.Clear();
            PreselectedClientId = 0;
        }
        finally
        {
            _isSettingClientNameProgrammatically = false;
        }
    }

    [RelayCommand]
    private async Task PickCollectorAsync()
    {
        if (Collectors.Count == 0)
        {
            await _dialogs.ShowAlertAsync("تنبيه", "لا يوجد محصّلون مضافون بعد. يرجى إضافة محصّل من تبويب الإعدادات أولاً.");
            return;
        }

        var names = Collectors.Select(c => c.Name).ToList();
        var currentIndex = SelectedCollector is null ? -1 : Collectors.IndexOf(SelectedCollector);
        var chosenIndex = await _dialogs.ShowPickerPopupAsync(
            "اختيار المحصّل",
            "اختر المحصّل / مسؤول التمويل:",
            names,
            currentIndex);

        if (chosenIndex.HasValue && chosenIndex.Value >= 0 && chosenIndex.Value < Collectors.Count)
        {
            SelectedCollector = Collectors[chosenIndex.Value];
        }
    }

    [RelayCommand]
    private void SetInstallmentsCountPreset(string countStr)
    {
        if (int.TryParse(countStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
        {
            InstallmentsCount = Math.Clamp(count, 1, 60);
        }
    }

    [RelayCommand]
    private void IncrementCount()
    {
        if (InstallmentsCount < 60)
        {
            InstallmentsCount++;
        }
    }

    [RelayCommand]
    private void DecrementCount()
    {
        if (InstallmentsCount > 1)
        {
            InstallmentsCount--;
        }
    }

    [RelayCommand]
    private void RebuildSchedulePreview()
    {
        PreviewInstallments.Clear();
        var startDate = FirstDueDate.Date;
        var count = Math.Clamp(InstallmentsCount, 1, 60);

        for (int i = 0; i < count; i++)
        {
            // استخدام تاريخ البداية الأصلي في AddMonths يحفظ يوم الشهر عند الانتقال من 31 إلى 28 ثم 31
            var due = startDate.AddMonths(i);

            PreviewInstallments.Add(new ScheduledInstallmentDraft
            {
                InstallmentNumber = i + 1,
                DueDate = due,
                AmountText = AmountText
            });
        }
    }

    [RelayCommand]
    private void RemovePreviewItem(ScheduledInstallmentDraft? draft)
    {
        if (draft is null || PreviewInstallments.Count <= 1)
        {
            return;
        }

        PreviewInstallments.Remove(draft);
        for (int i = 0; i < PreviewInstallments.Count; i++)
        {
            PreviewInstallments[i].InstallmentNumber = i + 1;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            int clientId;

            if (SelectedExistingClient is not null)
            {
                IsBusy = true;
                clientId = SelectedExistingClient.Id;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(ClientName))
                {
                    await _dialogs.ShowAlertAsync("تنبيه", "يرجى إدخال اسم العميل.");
                    return;
                }

                if (SelectedCollector is null)
                {
                    var msg = Collectors.Count == 0
                        ? "لا يوجد محصّلون مضافون بعد. يرجى إضافة محصّل من تبويب الإعدادات أولاً."
                        : "يرجى اختيار المحصّل / مسؤول التمويل.";
                    await _dialogs.ShowAlertAsync("تنبيه", msg);
                    return;
                }

                IsBusy = true;
                var newClient = new Client
                {
                    FullName = ClientName.Trim(),
                    CollectorId = SelectedCollector.Id,
                    CreatedAt = DateTime.UtcNow
                };

                clientId = await _database.SaveClientAsync(newClient);
            }

            if (PreviewInstallments.Count == 0)
            {
                await _dialogs.ShowAlertAsync("تنبيه", "يجب أن يحتوي الجدول على قسط واحد على الأقل.");
                return;
            }

            var installments = new List<Installment>(PreviewInstallments.Count);
            foreach (var draft in PreviewInstallments)
            {
                decimal? parsedAmount = null;
                if (!string.IsNullOrWhiteSpace(draft.AmountText))
                {
                    if (!TryParseAmount(draft.AmountText, out var amt) || amt <= 0)
                    {
                        await _dialogs.ShowAlertAsync("تنبيه", $"يرجى إدخال مبلغ صحيح للقسط رقم {draft.InstallmentNumber}.");
                        return;
                    }
                    parsedAmount = amt;
                }

                installments.Add(new Installment
                {
                    ClientId = clientId,
                    FinancingLabel = null,
                    Frequency = InstallmentFrequency.Monthly,
                    DueDate = draft.DueDate.Date,
                    Amount = parsedAmount,
                    IsPaid = false
                });
            }

            await _database.InsertInstallmentsAsync(installments);

            ClearSelectedClient();
            AmountText = string.Empty;

            await LoadLookupsAndSelectClientAsync(0);
            RebuildSchedulePreview();

            await _dialogs.ShowAlertAsync("تم الحفظ", $"تم حفظ {FormatInstallmentsCountArabic(installments.Count)} بنجاح.");
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ في الحفظ", $"تعذر حفظ البيانات.\n{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string FormatInstallmentsCountArabic(int count) => count switch
    {
        1 => "قسط واحد",
        2 => "قسطين",
        >= 3 and <= 10 => $"{count} أقساط",
        _ => $"{count} قسطاً"
    };

    private static bool TryParseAmount(string input, out decimal value)
    {
        var normalized = input.Trim()
            .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
            .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9')
            .Replace('٫', '.')
            .Replace(',', '.');

        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }
}
