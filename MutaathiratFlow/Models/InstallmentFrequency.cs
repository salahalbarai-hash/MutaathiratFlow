namespace TamweelFlow.Models;

/// <summary>
/// تكرار سداد القسط (شهري، ربعي، نصف سنوي، أو فردي مخصص).
/// </summary>
public enum InstallmentFrequency
{
    Custom = 0,
    Monthly = 1,
    Quarterly = 3,
    SemiAnnual = 6
}
