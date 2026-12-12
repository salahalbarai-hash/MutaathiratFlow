using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TamweelFlow.Data;
using TamweelFlow.Models;
using TamweelFlow.Services;
using TamweelFlow.Views;

namespace TamweelFlow.ViewModels;

public sealed partial class CollectorFilterChip : ObservableObject
{
    public int? CollectorId { get; init; }
    public string Name { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// نموذج العرض لشاشة إدارة العملاء مع البحث والتصفية حسب المحصّل.
/// </summary>
public sealed partial class ClientsManagementViewModel : BaseViewModel
{
    private readonly AppDatabase _database;
    private readonly DialogService _dialogs;
    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private List<ClientSummaryItem> _allClients = new();
    private int? _selectedCollectorId;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ObservableCollection<CollectorFilterChip> FilterChips { get; } = new();
    public ObservableCollection<ClientSummaryItem> FilteredClients { get; } = new();

    public ClientsManagementViewModel(AppDatabase database, DialogService dialogs)
    {
        _database = database;
        _dialogs = dialogs;
        Title = "العملاء والأقساط";
    }

    partial void OnSearchTextChanged(string value) => ApplyFilters();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            await LoadClientsAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    public async Task LoadClientsAsync()
    {
        await _loadLock.WaitAsync();
        try
        {
            await _database.InitializeAsync();

            var collectors = await _database.GetAllCollectorsAsync();
            var collectorMap = collectors.ToDictionary(c => c.Id, c => c.Name);

            FilterChips.Clear();
            FilterChips.Add(new CollectorFilterChip
            {
                CollectorId = null,
                Name = "الكل",
                IsSelected = !_selectedCollectorId.HasValue
            });

            foreach (var col in collectors.Where(c => c.IsActive))
            {
                FilterChips.Add(new CollectorFilterChip
                {
                    CollectorId = col.Id,
                    Name = col.Name,
                    IsSelected = _selectedCollectorId == col.Id
                });
            }

            var clients = await _database.GetAllClientsAsync();
            var installments = await _database.GetAllInstallmentsAsync();
            var groupedInstallments = installments.GroupBy(i => i.ClientId).ToDictionary(g => g.Key, g => g.ToList());
            var today = DateTime.Today;

            _allClients = clients.Select(client =>
            {
                groupedInstallments.TryGetValue(client.Id, out var clientInsts);
                clientInsts ??= new List<Installment>();

                var paidCount = clientInsts.Count(i => i.IsPaid);
                var overdueCount = clientInsts.Count(i => !i.IsPaid && i.DueDate.Date <= today);
                var upcomingCount = clientInsts.Count(i => !i.IsPaid && i.DueDate.Date > today);
                var nextUnpaid = clientInsts
                    .Where(i => !i.IsPaid)
                    .OrderBy(i => i.DueDate)
                    .Select(i => (DateTime?)i.DueDate)
                    .FirstOrDefault();

                return new ClientSummaryItem
                {
                    ClientId = client.Id,
                    FullName = client.FullName,
                    CollectorId = client.CollectorId,
                    CollectorName = collectorMap.TryGetValue(client.CollectorId, out var cName) ? cName : "غير محدد",
                    PhoneNumber = client.PhoneNumber,
                    TotalInstallments = clientInsts.Count,
                    PaidCount = paidCount,
                    OverdueCount = overdueCount,
                    UpcomingCount = upcomingCount,
                    NextUnpaidDueDate = nextUnpaid
                };
            }).ToList();

            ApplyFilters();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowAlertAsync("خطأ", $"تعذر تحميل قائمة العملاء.\n{ex.Message}");
        }
        finally
        {
            _loadLock.Release();
        }
    }

    [RelayCommand]
    private void SelectCollectorFilter(CollectorFilterChip? chip)
    {
        if (chip is null)
        {
            return;
        }

        _selectedCollectorId = chip.CollectorId;
        foreach (var item in FilterChips)
        {
            item.IsSelected = item.CollectorId == _selectedCollectorId;
        }

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var query = SearchText?.Trim() ?? string.Empty;

        var filtered = _allClients.Where(c =>
        {
            if (_selectedCollectorId.HasValue && c.CollectorId != _selectedCollectorId.Value)
            {
                return false;
            }

            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            return c.FullName.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                   (!string.IsNullOrEmpty(c.PhoneNumber) && c.PhoneNumber.Contains(query, StringComparison.OrdinalIgnoreCase));
        });

        FilteredClients.Clear();
        foreach (var item in filtered)
        {
            FilteredClients.Add(item);
        }
    }

    [RelayCommand]
    private async Task OpenClientDetailsAsync(ClientSummaryItem? item)
    {
        if (item is null)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(ClientDetailsPage)}?clientId={item.ClientId}");
    }

    [RelayCommand]
    private async Task GoToAddClientAsync()
    {
        await Shell.Current.GoToAsync($"//{nameof(AddClientInstallmentsPage)}");
    }
}
