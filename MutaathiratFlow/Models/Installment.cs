using SQLite;

namespace TamweelFlow.Models;

/// <summary>
/// يمثل قسطاً تمويلياً مرتبطاً بعميل محدد، ويمكن للعميل امتلاك عدة تمويلات وجداول سداد.
/// </summary>
[Table("Installments")]
public sealed class Installment
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ClientId { get; set; }

    [MaxLength(120)]
    public string? FinancingLabel { get; set; }

    public InstallmentFrequency Frequency { get; set; } = InstallmentFrequency.Monthly;

    [Indexed]
    public DateTime DueDate { get; set; }

    public decimal? Amount { get; set; }

    [Indexed]
    public bool IsPaid { get; set; }

    public DateTime? PaidDate { get; set; }
}
