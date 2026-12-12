namespace TamweelFlow.Models;

/// <summary>
/// حالة القسط للعرض في شاشات الإدارة والتفاصيل.
/// </summary>
public enum InstallmentStatus
{
    Paid,
    Overdue,
    DueToday,
    Upcoming
}

/// <summary>
/// يمثل خلية عميل واحدة تحت محصّل معين في التقرير اليومي.
/// </summary>
public sealed class ReportCellEntry
{
    public int ClientId { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public int CollectorId { get; init; }
    public string DueDateDisplay { get; init; } = string.Empty;
    public int PrimaryInstallmentId { get; init; }
    public IReadOnlyList<int> InstallmentIds { get; init; } = Array.Empty<int>();
    public IReadOnlyList<Installment> SourceInstallments { get; init; } = Array.Empty<Installment>();
    public DateTime EarliestDueDate { get; init; }
    public bool IsOverdueSection { get; init; }
}

/// <summary>
/// عمود محصّل واحد في قسم من التقرير مع صفوفه المرتبة.
/// </summary>
public sealed class ReportCollectorColumn
{
    public int CollectorId { get; init; }
    public string CollectorName { get; init; } = string.Empty;
    public IReadOnlyList<ReportCellEntry> Entries { get; init; } = Array.Empty<ReportCellEntry>();
}

/// <summary>
/// قسم واحد من التقرير اليومي (المتأخرون أو المواعيد القادمة).
/// </summary>
public sealed class ReportSection
{
    public string Title { get; init; } = string.Empty;
    public bool IsOverdueSection { get; init; }
    public IReadOnlyList<ReportCollectorColumn> Columns { get; init; } = Array.Empty<ReportCollectorColumn>();
    public int MaxRowCount { get; init; }
    public int TotalEntriesCount => Columns.Sum(c => c.Entries.Count);
}

/// <summary>
/// النموذج الكامل للتقرير اليومي المستخدم في المعاينة على الشاشة وتصدير PDF و PNG.
/// </summary>
public sealed class DailyReportData
{
    public DateTime ReferenceDate { get; init; }
    public int UpcomingDays { get; init; }
    public DateTime GeneratedAt { get; init; }
    public IReadOnlyList<Collector> ActiveCollectors { get; init; } = Array.Empty<Collector>();
    public ReportSection OverdueSection { get; init; } = new();
    public ReportSection UpcomingSection { get; init; } = new();
}

/// <summary>
/// عنصر عرض ملخص العميل في شاشة إدارة العملاء.
/// </summary>
public sealed class ClientSummaryItem
{
    public int ClientId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public int CollectorId { get; init; }
    public string CollectorName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public int TotalInstallments { get; init; }
    public int PaidCount { get; init; }
    public int OverdueCount { get; init; }
    public int UpcomingCount { get; init; }
    public DateTime? NextUnpaidDueDate { get; init; }

    public string SummaryLine =>
        $"الإجمالي: {TotalInstallments} | مسدد: {PaidCount} | متأخر: {OverdueCount} | قادم: {UpcomingCount}";
}

/// <summary>
/// عنصر عرض القسط مع حالته النصية واللونية في شاشة تفاصيل العميل.
/// </summary>
public sealed class InstallmentDisplayItem
{
    public Installment Model { get; init; } = new();
    public int Id => Model.Id;
    public int ClientId => Model.ClientId;
    public string? FinancingLabel => Model.FinancingLabel;
    public InstallmentFrequency Frequency => Model.Frequency;
    public DateTime DueDate => Model.DueDate;
    public decimal? Amount => Model.Amount;
    public bool IsPaid => Model.IsPaid;
    public DateTime? PaidDate => Model.PaidDate;

    public InstallmentStatus Status { get; init; }
    public string StatusText { get; init; } = string.Empty;
    public string DueDateFormatted => DueDate.ToString("yyyy/MM/dd");
    public string FrequencyText => Frequency switch
    {
        InstallmentFrequency.Monthly => "شهري",
        InstallmentFrequency.Quarterly => "ربعي",
        InstallmentFrequency.SemiAnnual => "نصف سنوي",
        _ => "فردي / مخصص"
    };
    public string AmountFormatted => Amount.HasValue ? $"{Amount.Value:N2}" : "غير محدد";
    public string PaidDateFormatted => PaidDate.HasValue ? $"تاريخ السداد: {PaidDate.Value:yyyy/MM/dd}" : string.Empty;
    public string FinancingDisplay => string.IsNullOrWhiteSpace(FinancingLabel) ? FrequencyText : $"{FinancingLabel} ({FrequencyText})";
}
