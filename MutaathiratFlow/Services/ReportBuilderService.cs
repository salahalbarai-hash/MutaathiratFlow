using System.Globalization;
using TamweelFlow.Data;
using TamweelFlow.Models;

namespace TamweelFlow.Services;

/// <summary>
/// يبني بيانات التقرير اليومي متعدد الأعمدة حسب المحصّلين النشطين وتواريخ الاستحقاق.
/// </summary>
public sealed class ReportBuilderService
{
    private readonly AppDatabase _database;

    public ReportBuilderService(AppDatabase database)
    {
        _database = database;
    }

    public async Task<DailyReportData> BuildDailyReportAsync(DateTime referenceDate, int upcomingDays)
    {
        var refDate = referenceDate.Date;
        var days = Math.Clamp(upcomingDays, 1, 60);
        var upcomingEndDate = refDate.AddDays(days);

        var collectors = await _database.GetActiveCollectorsAsync();
        var clients = await _database.GetAllClientsAsync();
        var unpaidInstallments = await _database.GetUnpaidInstallmentsUpToAsync(upcomingEndDate);

        var clientMap = clients.ToDictionary(c => c.Id);

        var overdueList = new List<(Client Client, Installment Installment)>();
        var upcomingList = new List<(Client Client, Installment Installment)>();

        foreach (var inst in unpaidInstallments)
        {
            if (!clientMap.TryGetValue(inst.ClientId, out var client))
            {
                continue;
            }

            var due = inst.DueDate.Date;
            if (due <= refDate)
            {
                overdueList.Add((client, inst));
            }
            else if (due > refDate && due <= upcomingEndDate)
            {
                upcomingList.Add((client, inst));
            }
        }

        var overdueSection = BuildSection(
            title: $"مواعيد المتعثرات إلى تاريخ {refDate.Day}",
            isOverdueSection: true,
            collectors: collectors,
            items: overdueList,
            referenceDate: refDate);

        var upcomingSection = BuildSection(
            title: $"مواعيد العملاء خلال الـ {days} أيام القادمة",
            isOverdueSection: false,
            collectors: collectors,
            items: upcomingList,
            referenceDate: refDate);

        return new DailyReportData
        {
            ReferenceDate = refDate,
            UpcomingDays = days,
            GeneratedAt = DateTime.Now,
            ActiveCollectors = collectors,
            OverdueSection = overdueSection,
            UpcomingSection = upcomingSection
        };
    }

    private static ReportSection BuildSection(
        string title,
        bool isOverdueSection,
        IReadOnlyList<Collector> collectors,
        List<(Client Client, Installment Installment)> items,
        DateTime referenceDate)
    {
        var columns = new List<ReportCollectorColumn>(collectors.Count);

        foreach (var collector in collectors)
        {
            var collectorItems = items
                .Where(x => x.Client.CollectorId == collector.Id)
                .GroupBy(x => x.Client.Id)
                .Select(group =>
                {
                    var orderedInstallments = group
                        .Select(x => x.Installment)
                        .OrderBy(i => i.DueDate)
                        .ThenBy(i => i.Id)
                        .ToList();

                    var earliest = orderedInstallments[0];
                    var client = group.First().Client;
                    var dueText = FormatDueDateCell(
                        earliest.DueDate.Date,
                        orderedInstallments.Count,
                        referenceDate,
                        isOverdueSection);

                    return new ReportCellEntry
                    {
                        ClientId = client.Id,
                        ClientName = client.FullName,
                        CollectorId = collector.Id,
                        DueDateDisplay = dueText,
                        PrimaryInstallmentId = earliest.Id,
                        InstallmentIds = orderedInstallments.Select(i => i.Id).ToList(),
                        SourceInstallments = orderedInstallments,
                        EarliestDueDate = earliest.DueDate.Date,
                        IsOverdueSection = isOverdueSection
                    };
                })
                .OrderBy(e => e.EarliestDueDate)
                .ThenBy(e => e.ClientName, StringComparer.CurrentCulture)
                .ToList();

            columns.Add(new ReportCollectorColumn
            {
                CollectorId = collector.Id,
                CollectorName = collector.Name,
                Entries = collectorItems
            });
        }

        var maxRows = columns.Count == 0 ? 0 : columns.Max(c => c.Entries.Count);

        return new ReportSection
        {
            Title = title,
            IsOverdueSection = isOverdueSection,
            Columns = columns,
            MaxRowCount = maxRows
        };
    }

    /// <summary>
    /// تنسيق تاريخ السداد:
    /// - إذا كان ضمن آخر 30 يوماً (أو خلال الـ 30 يوماً القادمة) يظهر رقم اليوم فقط (مثل 23، 1، 3).
    /// - إذا كان متأخراً من شهر أقدم (> 30 يوماً) يظهر يوم/شهر (مثل 1/11).
    /// - عند وجود أكثر من قسط لنفس العميل يضاف العدد مثل 1/11 (2).
    /// </summary>
    public static string FormatDueDateCell(
        DateTime dueDate,
        int installmentCount,
        DateTime referenceDate,
        bool isOverdueSection)
    {
        var due = dueDate.Date;
        var refDay = referenceDate.Date;

        string baseDateText;
        if (isOverdueSection)
        {
            var ageDays = (refDay - due).Days;
            baseDateText = ageDays <= 30
                ? due.Day.ToString(CultureInfo.InvariantCulture)
                : $"{due.Day.ToString(CultureInfo.InvariantCulture)}/{due.Month.ToString(CultureInfo.InvariantCulture)}";
        }
        else
        {
            var aheadDays = (due - refDay).Days;
            baseDateText = aheadDays <= 30
                ? due.Day.ToString(CultureInfo.InvariantCulture)
                : $"{due.Day.ToString(CultureInfo.InvariantCulture)}/{due.Month.ToString(CultureInfo.InvariantCulture)}";
        }

        return installmentCount > 1
            ? $"{baseDateText} ({installmentCount.ToString(CultureInfo.InvariantCulture)})"
            : baseDateText;
    }
}
