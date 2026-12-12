using TamweelFlow.Models;

namespace TamweelFlow.Services;

/// <summary>
/// واجهة موحدة لتصدير التقرير اليومي بصيغتي PDF و PNG مع الحفاظ على نفس التخطيط والاتجاه من اليمين لليسار.
/// </summary>
public interface IReportExportService
{
    Task<string> GeneratePdfAsync(DailyReportData report, CancellationToken cancellationToken = default);
    Task<string> GeneratePngAsync(DailyReportData report, CancellationToken cancellationToken = default);
}
