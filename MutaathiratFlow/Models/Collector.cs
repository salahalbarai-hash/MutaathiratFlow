using SQLite;

namespace TamweelFlow.Models;

/// <summary>
/// يمثل المحصّل أو مسؤول التمويل الذي يشرف على مجموعة من العملاء.
/// </summary>
[Table("Collectors")]
public sealed class Collector
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public override string ToString() => Name;
}
