using SQLite;

namespace TamweelFlow.Models;

/// <summary>
/// يمثل عميل التمويل (يدعم الأسماء المشتركة مثل: أحمد سليمان + قادري).
/// </summary>
[Table("Clients")]
public sealed class Client
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull, MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Indexed]
    public int CollectorId { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public override string ToString() => FullName;
}
