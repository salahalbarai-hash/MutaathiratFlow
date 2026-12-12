namespace TamweelFlow.Services;

/// <summary>
/// واجهة مساعدة لفتح ملفات PDF ومشاركة صور التقارير عبر واتساب أو قائمة المشاركة العامة.
/// </summary>
public interface IShareHelperService
{
    Task OpenPdfAsync(string pdfPath);
    Task ShareReportImageAsync(string pngPath, string title);
    Task ShareFileAsync(string filePath, string title);
}
