using Android.Content;
using Android.Graphics;
using Android.Graphics.Pdf;
using Android.Text;
using TamweelFlow.Models;
using TamweelFlow.Services;
using Color = Android.Graphics.Color;
using Paint = Android.Graphics.Paint;
using Path = System.IO.Path;
using RectF = Android.Graphics.RectF;

namespace TamweelFlow.Platforms.Android;

/// <summary>
/// خدمة تصدير التقرير اليومي على أندرويد باستخدام محرك Android Canvas و StaticLayout و PdfDocument
/// مع خط Cairo المدمج وتكيّف تلقائي للعرض وارتفاع الرؤوس عند تعدد المحصّلين (3 أو 4 فأكثر).
/// </summary>
public sealed class AndroidReportExportService : IReportExportService
{
    private const float BaseCanvasWidth = 1400f;
    private const float BasePdfLongSide = 1980f;
    private const float Margin = 44f;
    private const float MinCollectorHeaderHeight = 48f;
    private const float MinSubHeaderHeight = 42f;
    private const float MinDataRowHeight = 46f;
    private const float MaxSingleNameColumnWidth = 280f;
    private const float CellPaddingH = 12f;
    private const float CellPaddingV = 10f;

    private sealed record CollectorColumnLayout(float NameWidth, float DateWidth)
    {
        public float GroupWidth => NameWidth + DateWidth;
    }

    private sealed record ReportTableLayout(
        IReadOnlyList<CollectorColumnLayout> Columns,
        float TotalTableWidth,
        float CollectorFontSize,
        float SubHeaderFontSize,
        float CellFontSize);

    private Typeface? _regularTypeface;
    private Typeface? _boldTypeface;

    public async Task<string> GeneratePdfAsync(DailyReportData report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        await EnsureFontsLoadedAsync();

        var fileName = $"Portfolio_Report_{report.ReferenceDate:yyyyMMdd}_{DateTime.Now:HHmmss}.pdf";
        var outputPath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var naturalLayout = BuildReportLayout(report);
            int maxCollectors = naturalLayout.Columns.Count;
            bool useLandscape = maxCollectors >= 4 || naturalLayout.TotalTableWidth > (BaseCanvasWidth - (Margin * 2f));
            float pageWidth = useLandscape ? BasePdfLongSide : BaseCanvasWidth;
            float pageHeight = useLandscape ? BaseCanvasWidth : BasePdfLongSide;
            float contentWidth = pageWidth - (Margin * 2f);
            var layout = ScaleLayoutToFit(naturalLayout, contentWidth);
            float rightEdge = Margin + contentWidth;

            using var pdf = new PdfDocument();
            int pageNumber = 1;
            var pageInfo = new PdfDocument.PageInfo.Builder((int)pageWidth, (int)pageHeight, pageNumber).Create();
            var page = pdf.StartPage(pageInfo)!;
            var canvas = page.Canvas!;
            canvas.DrawColor(Color.White);

            float y = DrawTopBanner(canvas, report, Margin, contentWidth);

            void EnsureSpace(float neededHeight, Action? onNewPageHeader = null)
            {
                if (y + neededHeight <= pageHeight - Margin)
                {
                    return;
                }

                pdf.FinishPage(page);
                page.Dispose();
                pageNumber++;
                pageInfo = new PdfDocument.PageInfo.Builder((int)pageWidth, (int)pageHeight, pageNumber).Create();
                page = pdf.StartPage(pageInfo)!;
                canvas = page.Canvas!;
                canvas.DrawColor(Color.White);
                y = Margin;
                onNewPageHeader?.Invoke();
            }

            DrawSectionOnPdf(report.OverdueSection, layout, contentWidth, rightEdge, () => canvas, () => y, newY => y = newY, EnsureSpace);
            y += 32f;
            DrawSectionOnPdf(report.UpcomingSection, layout, contentWidth, rightEdge, () => canvas, () => y, newY => y = newY, EnsureSpace);

            pdf.FinishPage(page);
            page.Dispose();

            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            pdf.WriteTo(fs);
        }, cancellationToken);

        return outputPath;
    }

    public async Task<string> GeneratePngAsync(DailyReportData report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        await EnsureFontsLoadedAsync();

        var fileName = $"Portfolio_Report_{report.ReferenceDate:yyyyMMdd}_{DateTime.Now:HHmmss}.png";
        var outputPath = Path.Combine(FileSystem.CacheDirectory, fileName);

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var layout = BuildReportLayout(report);
            float contentWidth = layout.Columns.Count == 0 ? 560f : layout.TotalTableWidth;
            float canvasWidth = contentWidth + (Margin * 2f);
            float rightEdge = Margin + contentWidth;

            float totalHeight = MeasureTotalReportHeight(report, layout, contentWidth);
            int bmpWidth = (int)Math.Ceiling(canvasWidth);
            int bmpHeight = Math.Max((int)Math.Ceiling(totalHeight), 400);

            using var bitmap = Bitmap.CreateBitmap(bmpWidth, bmpHeight, Bitmap.Config.Argb8888!);
            using var canvas = new Canvas(bitmap!);
            canvas.DrawColor(Color.White);

            float y = DrawTopBanner(canvas, report, Margin, contentWidth);
            y = DrawSectionOnSingleCanvas(canvas, report.OverdueSection, layout, y, contentWidth, rightEdge);
            y += 32f;
            DrawSectionOnSingleCanvas(canvas, report.UpcomingSection, layout, y, contentWidth, rightEdge);

            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            bitmap!.Compress(Bitmap.CompressFormat.Png!, 100, fs);
        }, cancellationToken);

        return outputPath;
    }

    private async Task EnsureFontsLoadedAsync()
    {
        if (_regularTypeface is not null && _boldTypeface is not null)
        {
            return;
        }

        _regularTypeface = await LoadTypefaceAsync("Cairo-Regular.ttf", TypefaceStyle.Normal);
        _boldTypeface = await LoadTypefaceAsync("Cairo-Bold.ttf", TypefaceStyle.Bold);
    }

    private static async Task<Typeface> LoadTypefaceAsync(string fontFileName, TypefaceStyle fallbackStyle)
    {
        try
        {
            var assets = global::Android.App.Application.Context.Assets;
            if (assets is not null)
            {
                return Typeface.CreateFromAsset(assets, fontFileName)!;
            }
        }
        catch
        {
            // الانتقال إلى القراءة من حزمة التطبيق
        }

        try
        {
            var cachedFontPath = Path.Combine(FileSystem.CacheDirectory, fontFileName);
            if (!File.Exists(cachedFontPath))
            {
                await using var stream = await FileSystem.OpenAppPackageFileAsync(fontFileName);
                await using var outStream = File.Create(cachedFontPath);
                await stream.CopyToAsync(outStream);
            }

            return Typeface.CreateFromFile(cachedFontPath)!;
        }
        catch
        {
            return Typeface.DefaultFromStyle(fallbackStyle)!;
        }
    }

    private TextPaint CreateTextPaint(float size, Color color, bool bold = false, bool underline = false)
    {
        var paint = new TextPaint(PaintFlags.AntiAlias | PaintFlags.SubpixelText)
        {
            Color = color,
            TextSize = size
        };
        paint.SetTypeface(bold ? _boldTypeface : _regularTypeface);
        if (underline)
        {
            paint.UnderlineText = true;
        }
        return paint;
    }

    private static Paint CreateFillPaint(Color color) => new(PaintFlags.AntiAlias)
    {
        Color = color,
        StrokeWidth = 0f
    };

    private static Paint CreateBorderPaint(float strokeWidth = 2f)
    {
        var paint = new Paint(PaintFlags.AntiAlias)
        {
            Color = Color.ParseColor("#111827"),
            StrokeWidth = strokeWidth
        };
        paint.SetStyle(Paint.Style.Stroke);
        return paint;
    }

    private static StaticLayout CreateLayout(string text, TextPaint paint, int width, global::Android.Text.Layout.Alignment? alignment)
    {
        var safeText = text ?? string.Empty;
        var safeWidth = Math.Max(width, 10);
        var safeAlignment = alignment ?? global::Android.Text.Layout.Alignment.AlignNormal!;

        if (OperatingSystem.IsAndroidVersionAtLeast(23))
        {
            return StaticLayout.Builder
                .Obtain(safeText, 0, safeText.Length, paint, safeWidth)!
                .SetAlignment(safeAlignment)!
                .SetLineSpacing(0f, 1.08f)!
                .SetIncludePad(false)!
                .SetTextDirection(TextDirectionHeuristics.Rtl!)!
                .Build();
        }

#pragma warning disable CS0618, CA1422
        return new StaticLayout(safeText, paint, safeWidth, safeAlignment, 1.08f, 0f, false);
#pragma warning restore CS0618, CA1422
    }

    private ReportTableLayout BuildReportLayout(DailyReportData report)
    {
        int maxCollectors = Math.Max(report.OverdueSection.Columns.Count, report.UpcomingSection.Columns.Count);
        if (maxCollectors == 0)
        {
            return new ReportTableLayout(Array.Empty<CollectorColumnLayout>(), 0f, 22f, 17.5f, 19f);
        }

        float collectorFont = maxCollectors >= 6 ? 19f : 22f;
        float subHeaderFont = maxCollectors >= 6 ? 15.5f : 17.5f;
        float cellFont = maxCollectors >= 6 ? 17f : 19f;

        using var collectorPaint = CreateTextPaint(collectorFont, Color.ParseColor("#111827"), bold: true);
        using var subHeaderPaint = CreateTextPaint(subHeaderFont, Color.ParseColor("#111827"), bold: true);
        using var cellPaint = CreateTextPaint(cellFont, Color.ParseColor("#111827"), bold: true);

        float minNameHeaderWidth = MeasureSingleLineWidth("اسم العميل", subHeaderPaint) + (CellPaddingH * 2f) + 18f;
        float baseDateWidth = MeasureSingleLineWidth("موعد السداد", subHeaderPaint) + (CellPaddingH * 2f) + 18f;

        var columns = new List<CollectorColumnLayout>(maxCollectors);
        for (int i = 0; i < maxCollectors; i++)
        {
            float maxNameTextWidth = 0f;
            float maxDateTextWidth = 0f;
            float maxHeaderTextWidth = 0f;

            InspectSectionColumn(report.OverdueSection, i, collectorPaint, cellPaint, ref maxHeaderTextWidth, ref maxNameTextWidth, ref maxDateTextWidth);
            InspectSectionColumn(report.UpcomingSection, i, collectorPaint, cellPaint, ref maxHeaderTextWidth, ref maxNameTextWidth, ref maxDateTextWidth);

            float dateWidth = Math.Max(baseDateWidth, maxDateTextWidth + (CellPaddingH * 2f) + 12f);
            float nameWidth = Math.Clamp(Math.Max(minNameHeaderWidth, maxNameTextWidth + (CellPaddingH * 2f) + 22f), minNameHeaderWidth, MaxSingleNameColumnWidth);

            float minGroupForCollector = maxHeaderTextWidth + (CellPaddingH * 2f) + 20f;
            if (nameWidth + dateWidth < minGroupForCollector)
            {
                nameWidth = Math.Min(MaxSingleNameColumnWidth, minGroupForCollector - dateWidth);
            }

            columns.Add(new CollectorColumnLayout(nameWidth, dateWidth));
        }

        if (maxCollectors == 1)
        {
            using var noticePaint = CreateTextPaint(18f, Color.ParseColor("#6B7280"), bold: true);
            float minNoticeWidth = MeasureSingleLineWidth("لا توجد مواعيد في هذا القسم.", noticePaint) + (CellPaddingH * 2f) + 16f;
            if (columns[0].GroupWidth < minNoticeWidth)
            {
                columns[0] = columns[0] with { NameWidth = minNoticeWidth - columns[0].DateWidth };
            }
        }

        float totalWidth = 0f;
        foreach (var col in columns)
        {
            totalWidth += col.GroupWidth;
        }

        return new ReportTableLayout(columns, totalWidth, collectorFont, subHeaderFont, cellFont);
    }

    private static void InspectSectionColumn(
        ReportSection section,
        int columnIndex,
        TextPaint collectorPaint,
        TextPaint cellPaint,
        ref float maxHeaderTextWidth,
        ref float maxNameTextWidth,
        ref float maxDateTextWidth)
    {
        if (columnIndex >= section.Columns.Count)
        {
            return;
        }

        var column = section.Columns[columnIndex];
        maxHeaderTextWidth = Math.Max(maxHeaderTextWidth, MeasureSingleLineWidth(column.CollectorName, collectorPaint));

        foreach (var entry in column.Entries)
        {
            maxNameTextWidth = Math.Max(maxNameTextWidth, MeasureSingleLineWidth(entry.ClientName, cellPaint));
            maxDateTextWidth = Math.Max(maxDateTextWidth, MeasureSingleLineWidth(entry.DueDateDisplay, cellPaint));
        }
    }

    private static float MeasureSingleLineWidth(string? text, TextPaint paint)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0f;
        }

        return paint.MeasureText(text.Trim()) + 4f;
    }

    private static ReportTableLayout ScaleLayoutToFit(ReportTableLayout layout, float maxAllowedWidth)
    {
        if (layout.Columns.Count == 0 || layout.TotalTableWidth <= maxAllowedWidth || layout.TotalTableWidth <= 0f)
        {
            return layout;
        }

        float scale = maxAllowedWidth / layout.TotalTableWidth;
        var scaledColumns = new List<CollectorColumnLayout>(layout.Columns.Count);
        foreach (var col in layout.Columns)
        {
            scaledColumns.Add(new CollectorColumnLayout(col.NameWidth * scale, col.DateWidth * scale));
        }

        return new ReportTableLayout(
            scaledColumns,
            maxAllowedWidth,
            Math.Max(14f, layout.CollectorFontSize * scale),
            Math.Max(12f, layout.SubHeaderFontSize * scale),
            Math.Max(13f, layout.CellFontSize * scale));
    }

    private (float CollectorHeaderHeight, float SubHeaderHeight) MeasureHeaderHeights(
        ReportSection section,
        ReportTableLayout layout)
    {
        using var collectorPaint = CreateTextPaint(layout.CollectorFontSize, Color.ParseColor("#111827"), bold: true);
        using var subHeaderPaint = CreateTextPaint(layout.SubHeaderFontSize, Color.ParseColor("#111827"), bold: true);

        float maxCollectorHeight = MinCollectorHeaderHeight;
        float maxSubHeight = MinSubHeaderHeight;

        for (int i = 0; i < section.Columns.Count; i++)
        {
            var colLayout = layout.Columns[i];
            int groupTextWidth = (int)Math.Max(colLayout.GroupWidth - (CellPaddingH * 2f), 16);
            using var headerLayout = CreateLayout(section.Columns[i].CollectorName, collectorPaint, groupTextWidth, global::Android.Text.Layout.Alignment.AlignCenter);
            maxCollectorHeight = Math.Max(maxCollectorHeight, headerLayout.Height + (CellPaddingV * 2f));

            int nameTextWidth = (int)Math.Max(colLayout.NameWidth - (CellPaddingH * 2f), 16);
            int dateTextWidth = (int)Math.Max(colLayout.DateWidth - (CellPaddingH * 2f), 16);
            using var nameSubLayout = CreateLayout("اسم العميل", subHeaderPaint, nameTextWidth, global::Android.Text.Layout.Alignment.AlignCenter);
            using var dateSubLayout = CreateLayout("موعد السداد", subHeaderPaint, dateTextWidth, global::Android.Text.Layout.Alignment.AlignCenter);
            float subNeeded = Math.Max(nameSubLayout.Height, dateSubLayout.Height) + (CellPaddingV * 2f);
            maxSubHeight = Math.Max(maxSubHeight, subNeeded);
        }

        return (maxCollectorHeight, maxSubHeight);
    }

    private float DrawTopBanner(Canvas canvas, DailyReportData report, float startY, float contentWidth)
    {
        using var datePaint = CreateTextPaint(20f, Color.ParseColor("#374151"), bold: true);
        var bannerText = $"تقرير مواعيد السداد اليومي — التاريخ المرجعي: {report.ReferenceDate:yyyy/MM/dd}";
        using var layout = CreateLayout(bannerText, datePaint, (int)contentWidth, global::Android.Text.Layout.Alignment.AlignNormal);
        canvas.Save();
        canvas.Translate(Margin, startY);
        layout.Draw(canvas);
        canvas.Restore();
        return startY + layout.Height + 18f;
    }

    private float MeasureTotalReportHeight(DailyReportData report, ReportTableLayout layout, float contentWidth)
    {
        float y = Margin;
        using var datePaint = CreateTextPaint(20f, Color.ParseColor("#374151"), bold: true);
        using var bannerLayout = CreateLayout($"تقرير مواعيد السداد اليومي — التاريخ المرجعي: {report.ReferenceDate:yyyy/MM/dd}", datePaint, (int)contentWidth, global::Android.Text.Layout.Alignment.AlignNormal);
        y += bannerLayout.Height + 18f;

        y += MeasureSectionHeight(report.OverdueSection, layout, contentWidth);
        y += 32f;
        y += MeasureSectionHeight(report.UpcomingSection, layout, contentWidth);
        y += Margin;
        return y;
    }

    private float MeasureSectionHeight(ReportSection section, ReportTableLayout layout, float contentWidth)
    {
        using var titlePaint = CreateTextPaint(28f, Color.ParseColor("#DC2626"), bold: true, underline: true);
        using var titleLayout = CreateLayout(section.Title, titlePaint, (int)contentWidth, global::Android.Text.Layout.Alignment.AlignNormal);

        float height = titleLayout.Height + 14f;

        if (section.Columns.Count == 0)
        {
            return height + MinDataRowHeight;
        }

        var (collectorHeaderHeight, subHeaderHeight) = MeasureHeaderHeights(section, layout);
        height += collectorHeaderHeight + subHeaderHeight;

        if (section.MaxRowCount == 0)
        {
            return height + MinDataRowHeight;
        }

        using var cellPaint = CreateTextPaint(layout.CellFontSize, Color.ParseColor("#111827"), bold: true);
        for (int row = 0; row < section.MaxRowCount; row++)
        {
            height += MeasureRowHeight(section, row, layout, cellPaint);
        }

        return height;
    }

    private static float MeasureRowHeight(
        ReportSection section,
        int rowIndex,
        ReportTableLayout layout,
        TextPaint cellPaint)
    {
        float maxHeight = MinDataRowHeight;

        for (int i = 0; i < section.Columns.Count; i++)
        {
            var col = section.Columns[i];
            if (rowIndex >= col.Entries.Count)
            {
                continue;
            }

            var colLayout = layout.Columns[i];
            int nameTextWidth = (int)Math.Max(colLayout.NameWidth - (CellPaddingH * 2f), 20);
            int dateTextWidth = (int)Math.Max(colLayout.DateWidth - (CellPaddingH * 2f), 20);

            var entry = col.Entries[rowIndex];
            using var nameLayout = CreateLayout(entry.ClientName, cellPaint, nameTextWidth, global::Android.Text.Layout.Alignment.AlignCenter);
            using var dateLayout = CreateLayout(entry.DueDateDisplay, cellPaint, dateTextWidth, global::Android.Text.Layout.Alignment.AlignCenter);
            float needed = Math.Max(nameLayout.Height, dateLayout.Height) + (CellPaddingV * 2f);
            if (needed > maxHeight)
            {
                maxHeight = needed;
            }
        }

        return maxHeight;
    }

    private float DrawSectionOnSingleCanvas(
        Canvas canvas,
        ReportSection section,
        ReportTableLayout layout,
        float startY,
        float contentWidth,
        float rightEdge)
    {
        float y = DrawSectionTitle(canvas, section.Title, startY, contentWidth);

        if (section.Columns.Count == 0)
        {
            return DrawEmptyNoticeRow(canvas, y, rightEdge, contentWidth, "لا يوجد محصّلون نشطون لعرض التقرير.");
        }

        float sectionTableWidth = GetSectionTableWidth(section, layout);
        var (collectorHeaderHeight, subHeaderHeight) = MeasureHeaderHeights(section, layout);

        y = DrawTableHeaders(canvas, section, layout, y, rightEdge, collectorHeaderHeight, subHeaderHeight);

        if (section.MaxRowCount == 0)
        {
            return DrawEmptyNoticeRow(canvas, y, rightEdge, sectionTableWidth, "لا توجد مواعيد في هذا القسم.");
        }

        using var cellPaint = CreateTextPaint(layout.CellFontSize, Color.ParseColor("#111827"), bold: true);
        using var borderPaint = CreateBorderPaint(1.8f);

        for (int row = 0; row < section.MaxRowCount; row++)
        {
            float rowHeight = MeasureRowHeight(section, row, layout, cellPaint);
            DrawDataRow(canvas, section, layout, row, y, rowHeight, rightEdge, cellPaint, borderPaint);
            y += rowHeight;
        }

        return y;
    }

    private void DrawSectionOnPdf(
        ReportSection section,
        ReportTableLayout layout,
        float contentWidth,
        float rightEdge,
        Func<Canvas> getCanvas,
        Func<float> getY,
        Action<float> setY,
        Action<float, Action?> ensureSpace)
    {
        using var titlePaint = CreateTextPaint(28f, Color.ParseColor("#DC2626"), bold: true, underline: true);
        using var titleLayout = CreateLayout(section.Title, titlePaint, (int)contentWidth, global::Android.Text.Layout.Alignment.AlignNormal);

        if (section.Columns.Count == 0)
        {
            ensureSpace(titleLayout.Height + 14f + MinDataRowHeight, null);
            setY(DrawSectionTitle(getCanvas(), section.Title, getY(), contentWidth));
            setY(DrawEmptyNoticeRow(getCanvas(), getY(), rightEdge, contentWidth, "لا يوجد محصّلون نشطون لعرض التقرير."));
            return;
        }

        float sectionTableWidth = GetSectionTableWidth(section, layout);
        var (collectorHeaderHeight, subHeaderHeight) = MeasureHeaderHeights(section, layout);

        float headerTotal = titleLayout.Height + 14f + collectorHeaderHeight + subHeaderHeight + MinDataRowHeight;
        ensureSpace(headerTotal, null);

        setY(DrawSectionTitle(getCanvas(), section.Title, getY(), contentWidth));
        setY(DrawTableHeaders(getCanvas(), section, layout, getY(), rightEdge, collectorHeaderHeight, subHeaderHeight));

        if (section.MaxRowCount == 0)
        {
            setY(DrawEmptyNoticeRow(getCanvas(), getY(), rightEdge, sectionTableWidth, "لا توجد مواعيد في هذا القسم."));
            return;
        }

        using var cellPaint = CreateTextPaint(layout.CellFontSize, Color.ParseColor("#111827"), bold: true);
        using var borderPaint = CreateBorderPaint(1.8f);

        for (int row = 0; row < section.MaxRowCount; row++)
        {
            float rowHeight = MeasureRowHeight(section, row, layout, cellPaint);
            ensureSpace(rowHeight, () =>
            {
                var updatedY = DrawTableHeaders(getCanvas(), section, layout, getY(), rightEdge, collectorHeaderHeight, subHeaderHeight);
                setY(updatedY);
            });

            DrawDataRow(getCanvas(), section, layout, row, getY(), rowHeight, rightEdge, cellPaint, borderPaint);
            setY(getY() + rowHeight);
        }
    }

    private static float GetSectionTableWidth(ReportSection section, ReportTableLayout layout)
    {
        float sum = 0f;
        int count = Math.Min(section.Columns.Count, layout.Columns.Count);
        for (int i = 0; i < count; i++)
        {
            sum += layout.Columns[i].GroupWidth;
        }
        return sum;
    }

    private float DrawSectionTitle(Canvas canvas, string title, float startY, float contentWidth)
    {
        using var titlePaint = CreateTextPaint(28f, Color.ParseColor("#DC2626"), bold: true, underline: true);
        using var titleLayout = CreateLayout(title, titlePaint, (int)contentWidth, global::Android.Text.Layout.Alignment.AlignNormal);
        canvas.Save();
        canvas.Translate(Margin, startY);
        titleLayout.Draw(canvas);
        canvas.Restore();
        return startY + titleLayout.Height + 14f;
    }

    private float DrawTableHeaders(
        Canvas canvas,
        ReportSection section,
        ReportTableLayout layout,
        float startY,
        float rightEdge,
        float collectorHeaderHeight,
        float subHeaderHeight)
    {
        using var headerFill = CreateFillPaint(Color.ParseColor("#E5E7EB"));
        using var subHeaderFill = CreateFillPaint(Color.ParseColor("#F3F4F6"));
        using var borderPaint = CreateBorderPaint(2f);
        using var collectorPaint = CreateTextPaint(layout.CollectorFontSize, Color.ParseColor("#111827"), bold: true);
        using var subHeaderPaint = CreateTextPaint(layout.SubHeaderFontSize, Color.ParseColor("#111827"), bold: true);

        // صف أسماء المحصّلين (من اليمين لليسار)
        float cursorRight = rightEdge;
        for (int i = 0; i < section.Columns.Count; i++)
        {
            float groupWidth = layout.Columns[i].GroupWidth;
            float groupRight = cursorRight;
            float groupLeft = groupRight - groupWidth;

            var rect = new RectF(groupLeft, startY, groupRight, startY + collectorHeaderHeight);
            canvas.DrawRect(rect, headerFill);
            canvas.DrawRect(rect, borderPaint);

            DrawCenteredText(canvas, section.Columns[i].CollectorName, collectorPaint, rect);
            cursorRight = groupLeft;
        }

        float subY = startY + collectorHeaderHeight;

        // صف الأعمدة الفرعية: اسم العميل (يمين) | موعد السداد (يسار)
        cursorRight = rightEdge;
        for (int i = 0; i < section.Columns.Count; i++)
        {
            var colLayout = layout.Columns[i];
            float groupRight = cursorRight;
            float nameLeft = groupRight - colLayout.NameWidth;
            float dateLeft = nameLeft - colLayout.DateWidth;

            var nameRect = new RectF(nameLeft, subY, groupRight, subY + subHeaderHeight);
            var dateRect = new RectF(dateLeft, subY, nameLeft, subY + subHeaderHeight);

            canvas.DrawRect(nameRect, subHeaderFill);
            canvas.DrawRect(nameRect, borderPaint);
            DrawCenteredText(canvas, "اسم العميل", subHeaderPaint, nameRect);

            canvas.DrawRect(dateRect, subHeaderFill);
            canvas.DrawRect(dateRect, borderPaint);
            DrawCenteredText(canvas, "موعد السداد", subHeaderPaint, dateRect);

            cursorRight = dateLeft;
        }

        return subY + subHeaderHeight;
    }

    private void DrawDataRow(
        Canvas canvas,
        ReportSection section,
        ReportTableLayout layout,
        int rowIndex,
        float startY,
        float rowHeight,
        float rightEdge,
        TextPaint cellPaint,
        Paint borderPaint)
    {
        float cursorRight = rightEdge;

        for (int i = 0; i < section.Columns.Count; i++)
        {
            var colLayout = layout.Columns[i];
            float groupRight = cursorRight;
            float nameLeft = groupRight - colLayout.NameWidth;
            float dateLeft = nameLeft - colLayout.DateWidth;

            var nameRect = new RectF(nameLeft, startY, groupRight, startY + rowHeight);
            var dateRect = new RectF(dateLeft, startY, nameLeft, startY + rowHeight);

            canvas.DrawRect(nameRect, borderPaint);
            canvas.DrawRect(dateRect, borderPaint);

            var col = section.Columns[i];
            if (rowIndex < col.Entries.Count)
            {
                var entry = col.Entries[rowIndex];
                DrawCenteredText(canvas, entry.ClientName, cellPaint, nameRect);
                DrawCenteredText(canvas, entry.DueDateDisplay, cellPaint, dateRect);
            }

            cursorRight = dateLeft;
        }
    }

    private float DrawEmptyNoticeRow(Canvas canvas, float startY, float rightEdge, float tableWidth, string message)
    {
        using var borderPaint = CreateBorderPaint(1.8f);
        using var textPaint = CreateTextPaint(18f, Color.ParseColor("#6B7280"), bold: true);
        var rect = new RectF(rightEdge - tableWidth, startY, rightEdge, startY + MinDataRowHeight);
        canvas.DrawRect(rect, borderPaint);
        DrawCenteredText(canvas, message, textPaint, rect);
        return startY + MinDataRowHeight;
    }

    private static void DrawCenteredText(Canvas canvas, string text, TextPaint paint, RectF rect)
    {
        int availableWidth = (int)Math.Max(rect.Width() - (CellPaddingH * 2f), 10);
        using var layout = CreateLayout(text, paint, availableWidth, global::Android.Text.Layout.Alignment.AlignCenter);
        float dx = rect.Left + CellPaddingH;
        float dy = rect.Top + Math.Max((rect.Height() - layout.Height) / 2f, 2f);

        canvas.Save();
        canvas.Translate(dx, dy);
        layout.Draw(canvas);
        canvas.Restore();
    }
}
